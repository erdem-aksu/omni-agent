using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Approvals;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Localization;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class TelegramApprovalTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string BotToken = "1111:approval_bot_secret_approval_bot_1";
    private const long ApproverId = 42;

    private readonly FakeTelegramHandler _telegram = new();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddHttpClient(TelegramApprovalChannel.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _telegram);
    }

    [Fact]
    public async Task Configured_Approver_Should_Decide_Once_And_Be_Audited()
    {
        var request = await ArrangeAsync();
        await RunAsync();

        var sent = _telegram.Sent.ShouldHaveSingleItem();
        sent.ChatId.ShouldBe(ApproverId);
        sent.Text.ShouldContain("Delete");
        sent.Text.ShouldNotContain("secret-argument");
        sent.Text.ShouldNotContain(BotToken);

        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();

        (await GetRequestAsync(request.Id)).Status.ShouldBe(ApprovalRequestStatus.Approved);
        var audit = (await GetAuditAsync()).ShouldHaveSingleItem();
        audit.ShouldBe($"[Audit] telegram:{ApproverId} approved: Delete 'secret-argument'");

        // Replaying the same button, and pressing the other one, change nothing.
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        _telegram.Press(sent.RejectData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();

        (await GetRequestAsync(request.Id)).Status.ShouldBe(ApprovalRequestStatus.Approved);
        (await GetAuditAsync()).Count.ShouldBe(1);
        _telegram.Sent.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(7, ApproverId, 0, null)]
    [InlineData(ApproverId, 7, 0, null)]
    [InlineData(ApproverId, ApproverId, 1, null)]
    [InlineData(ApproverId, ApproverId, 0, "oa:forged-nonce:y")]
    [InlineData(ApproverId, ApproverId, 0, "oa:y")]
    public async Task Wrong_Identity_Message_Or_Data_Should_Be_Refused(
        long userId,
        long chatId,
        int messageOffset,
        string? data)
    {
        var request = await ArrangeAsync();
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();

        _telegram.Press(data ?? sent.ApproveData, userId, chatId, sent.MessageId + messageOffset);
        await RunAsync();

        await ShouldBeUntouchedAsync(request.Id);
    }

    [Fact]
    public async Task Removed_Approver_Should_Be_Refused()
    {
        var request = await ArrangeAsync();
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();

        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IRepository<AgentApprover, Guid>>().DeleteAsync(x => x.UserId == ApproverId.ToString())
        );
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();

        await ShouldBeUntouchedAsync(request.Id);
    }

    [Fact]
    public async Task Approver_Of_Another_Agent_Should_Be_Refused()
    {
        var request = await ArrangeAsync();
        await RunAsync();
        var first = _telegram.Sent.ShouldHaveSingleItem();

        await ArrangeAsync(approverId: 77, configureBot: false);
        await RunAsync();
        var second = _telegram.Sent.Last();
        second.ChatId.ShouldBe(77);

        // The second agent's approver presses the first agent's button from their own chat.
        _telegram.Press(first.ApproveData, 77, 77, second.MessageId);
        await RunAsync();

        await ShouldBeUntouchedAsync(request.Id);
    }

    [Fact]
    public async Task Expired_Request_Should_Not_Be_Approved()
    {
        var request = await ArrangeAsync();
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();

        await WithUnitOfWorkAsync(
            async () =>
            {
                var repository = ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>();
                var entity = await repository.GetAsync(request.Id);
                entity.ExpiresAtUtc = Now.AddSeconds(-1);
                await repository.UpdateAsync(entity);
            }
        );
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();

        (await GetRequestAsync(request.Id)).Status.ShouldBe(ApprovalRequestStatus.Expired);
        (await GetAuditAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task An_Answer_Required_Request_Should_Take_The_Answer_From_Telegram()
    {
        var request = await ArrangeAsync(answerRequired: true);
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();

        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();

        await ShouldBeUntouchedAsync(request.Id);

        var localizer = ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();
        var prompt = _telegram.Prompts.ShouldHaveSingleItem();
        prompt.ChatId.ShouldBe(ApproverId);
        prompt.Text.ShouldBe(localizer["ApprovalMessageAnswerPrompt"].Value);
        prompt.Text.ShouldNotContain("secret-argument");
        _telegram.Answers.ShouldBe([localizer["ApprovalMessageAnswerPrompt"].Value]);

        _telegram.Reply("the answer", ApproverId, ApproverId, prompt.MessageId);
        await RunAsync();

        var decided = await GetRequestAsync(request.Id);
        decided.Status.ShouldBe(ApprovalRequestStatus.Approved);
        decided.Answer.ShouldBe("the answer");
        (await GetAuditAsync()).ShouldHaveSingleItem()
            .ShouldBe($"[Audit] telegram:{ApproverId} approved: Delete 'secret-argument'");
    }

    [Fact]
    public async Task An_Answer_Required_Request_Should_Still_Accept_A_Reject()
    {
        var request = await ArrangeAsync(answerRequired: true);
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();

        _telegram.Press(sent.RejectData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();

        var decided = await GetRequestAsync(request.Id);
        decided.Status.ShouldBe(ApprovalRequestStatus.Rejected);
        decided.Answer.ShouldBeNull();
        _telegram.Prompts.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_Answer_From_A_Non_Approver_Should_Be_Ignored()
    {
        var request = await ArrangeAsync(answerRequired: true);
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();
        var prompt = _telegram.Prompts.ShouldHaveSingleItem();

        _telegram.Reply("not from an approver", 7, ApproverId, prompt.MessageId);
        await RunAsync();

        await ShouldBeUntouchedAsync(request.Id);
        _telegram.Prompts.Count.ShouldBe(1);

        // The prompt still belongs to the approver.
        _telegram.Reply("the answer", ApproverId, ApproverId, prompt.MessageId);
        await RunAsync();

        (await GetRequestAsync(request.Id)).Status.ShouldBe(ApprovalRequestStatus.Approved);
    }

    [Fact]
    public async Task A_Replayed_Answer_Should_Be_Ignored()
    {
        var request = await ArrangeAsync(answerRequired: true);
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();
        var prompt = _telegram.Prompts.ShouldHaveSingleItem();

        _telegram.Reply("the answer", ApproverId, ApproverId, prompt.MessageId);
        await RunAsync();
        _telegram.Reply("the answer", ApproverId, ApproverId, prompt.MessageId);
        await RunAsync();

        var decided = await GetRequestAsync(request.Id);
        decided.Status.ShouldBe(ApprovalRequestStatus.Approved);
        decided.Answer.ShouldBe("the answer");
        (await GetAuditAsync()).Count.ShouldBe(1);
    }

    [Fact]
    public async Task An_Empty_Answer_Should_Ask_Again()
    {
        var request = await ArrangeAsync(answerRequired: true);
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();
        var first = _telegram.Prompts.ShouldHaveSingleItem();

        _telegram.Reply("   ", ApproverId, ApproverId, first.MessageId);
        await RunAsync();

        await ShouldBeUntouchedAsync(request.Id);
        _telegram.Prompts.Count.ShouldBe(2);

        _telegram.Reply("the answer", ApproverId, ApproverId, _telegram.Prompts.Last().MessageId);
        await RunAsync();

        (await GetRequestAsync(request.Id)).Status.ShouldBe(ApprovalRequestStatus.Approved);
    }

    [Fact]
    public async Task An_Over_Long_Answer_Should_Be_Truncated()
    {
        var request = await ArrangeAsync(answerRequired: true);
        await RunAsync();
        var sent = _telegram.Sent.ShouldHaveSingleItem();
        _telegram.Press(sent.ApproveData, ApproverId, ApproverId, sent.MessageId);
        await RunAsync();
        var prompt = _telegram.Prompts.ShouldHaveSingleItem();

        _telegram.Reply(new string('a', ApprovalDecisionManager.MaxAnswerLength + 100), ApproverId, ApproverId, prompt.MessageId);
        await RunAsync();

        var decided = await GetRequestAsync(request.Id);
        decided.Status.ShouldBe(ApprovalRequestStatus.Approved);
        decided.Answer!.Length.ShouldBe(ApprovalDecisionManager.MaxAnswerLength);
    }

    [Fact]
    public async Task Concurrent_Decisions_Should_Have_Exactly_One_Winner()
    {
        var request = await ArrangeAsync();
        var manager = ServiceProvider.GetRequiredService<ApprovalDecisionManager>();
        ApprovalRequest first = null!;
        ApprovalRequest second = null!;

        // Both deciders read the request while it is still pending.
        await WithUnitOfWorkAsync(async () => first = (await manager.FindAsync(x => x.Id == request.Id))!);
        await WithUnitOfWorkAsync(async () => second = (await manager.FindAsync(x => x.Id == request.Id))!);

        var firstWon = false;
        var secondWon = false;
        await WithUnitOfWorkAsync(async () => firstWon = await manager.TryDecideAsync(first, true, null, "first"));
        await WithUnitOfWorkAsync(async () => secondWon = await manager.TryDecideAsync(second, false, null, "second"));

        firstWon.ShouldBeTrue();
        secondWon.ShouldBeFalse();
        (await GetRequestAsync(request.Id)).Status.ShouldBe(ApprovalRequestStatus.Approved);
        (await GetAuditAsync()).ShouldHaveSingleItem().ShouldContain("first approved");
    }

    [Fact]
    public async Task Lost_Agent_Should_Have_Only_Its_Pending_Requests_Expired()
    {
        var lost = await ArrangeAsync();
        var other = await ArrangeAsync(configureBot: false);
        var manager = ServiceProvider.GetRequiredService<ApprovalDecisionManager>();

        await WithUnitOfWorkAsync(() => manager.ExpirePendingForAgentAsync(lost.AgentId!.Value));

        (await GetRequestAsync(lost.Id)).Status.ShouldBe(ApprovalRequestStatus.Expired);
        (await GetRequestAsync(other.Id)).Status.ShouldBe(ApprovalRequestStatus.Pending);
    }

    [Fact]
    public async Task Bot_Should_Stay_Off_Without_Configuration_Or_Approvers()
    {
        await ArrangeAsync(configureBot: false);
        (await ProcessAsync()).ShouldBeFalse();
        _telegram.Calls.ShouldBe(0);

        await ConfigureBotAsync();
        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IRepository<AgentApprover, Guid>>().DeleteAsync(x => x.UserId == ApproverId.ToString())
        );
        await RunAsync();

        _telegram.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task Bot_Should_Not_Be_Shared_With_An_Agent()
    {
        var request = await ArrangeAsync();

        await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IRepository<AgentPlugin, Guid>>().InsertAsync(
                new AgentPlugin(Guid.NewGuid())
                {
                    AgentId = request.AgentId!.Value,
                    PluginName = "Telegram",
                    Configuration = new AgentPluginConfigurationDictionary
                    {
                        ["BotToken"] = ServiceProvider.GetRequiredService<Volo.Abp.Security.Encryption.IStringEncryptionService>()
                            .Encrypt("1111:a_rotated_secret_of_the_same_bot_123")
                    }
                }
            )
        );

        (await ProcessAsync()).ShouldBeFalse();
        _telegram.Calls.ShouldBe(0);

        await Should.ThrowAsync<UserFriendlyException>(() => ConfigureBotAsync());
    }

    [Fact]
    public async Task Only_The_Owner_Should_Manage_Approvers()
    {
        var request = await ArrangeAsync();
        var service = ServiceProvider.GetRequiredService<IApprovalChannelAppService>();
        var update = new AgentApproversUpdateDto
        {
            AgentId = request.AgentId!.Value,
            Approvers = [new AgentApproverDto { Channel = TelegramApprovalChannel.ChannelName, UserId = "9", RecipientId = "9" }]
        };

        using (SignIn(Guid.NewGuid()))
        {
            await WithUnitOfWorkAsync(
                async () =>
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => service.UpdateApproversAsync(update));
                    await Should.ThrowAsync<EntityNotFoundException>(() => service.GetApproversAsync(update.AgentId));
                }
            );
        }
    }

    private DateTime Now => ServiceProvider.GetRequiredService<IClock>().Now;

    private IDisposable SignIn(Guid userId) =>
        ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>()
            .Change(new ClaimsPrincipal(new ClaimsIdentity([new Claim(AbpClaimTypes.UserId, userId.ToString())], "test")));

    private Task ConfigureBotAsync() =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IApprovalChannelAppService>()
                .UpdateSettingsAsync(
                    new ApprovalChannelSettingsUpdateDto
                    {
                        Channel = TelegramApprovalChannel.ChannelName,
                        Values = new() { [TelegramApprovalChannel.BotTokenSetting] = BotToken }
                    }
                )
        );

    private async Task<bool> ProcessAsync() =>
        await ServiceProvider.GetRequiredService<ApprovalChannelProcessor>()
            .RunOnceAsync(ServiceProvider.GetRequiredService<TelegramApprovalChannel>(), CancellationToken.None);

    private async Task RunAsync() => (await ProcessAsync()).ShouldBeTrue();

    private async Task<ApprovalRequest> ArrangeAsync(long approverId = ApproverId, bool configureBot = true, bool answerRequired = false)
    {
        var request = new ApprovalRequest();

        await WithUnitOfWorkAsync(
            async () =>
            {
                var suffix = Guid.NewGuid().ToString("N")[..8];
                var user = new IdentityUser(Guid.NewGuid(), $"owner-{suffix}", $"owner-{suffix}@omniagent.test");
                await ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>().InsertAsync(user, autoSave: true);

                var node = new Node { Name = $"node-{suffix}", Host = "localhost", Config = "{}", MaxAgents = 10 };
                await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

                var agent = new Agent(Guid.NewGuid())
                {
                    UserId = user.Id,
                    NodeId = node.Id,
                    Name = $"agent-{suffix}",
                    Version = "1.0.0",
                    ModelConfig = new AgentModelConfig(Guid.NewGuid()) { Type = "test", Model = "test" }
                };
                await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

                await ServiceProvider.GetRequiredService<IRepository<AgentApprover, Guid>>().InsertAsync(
                    new AgentApprover(Guid.NewGuid())
                    {
                        AgentId = agent.Id,
                        Channel = TelegramApprovalChannel.ChannelName,
                        UserId = approverId.ToString(),
                        RecipientId = approverId.ToString()
                    },
                    autoSave: true
                );

                request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().InsertAsync(
                    new ApprovalRequest
                    {
                        ExternalId = Guid.NewGuid().ToString("N"),
                        AgentId = agent.Id,
                        NodeId = node.Id,
                        PluginName = "FileSystem",
                        Action = "Delete 'secret-argument'",
                        AnswerRequired = answerRequired,
                        Status = ApprovalRequestStatus.Pending,
                        RequestedAtUtc = Now,
                        ExpiresAtUtc = Now.AddMinutes(5)
                    },
                    autoSave: true
                );
            }
        );

        if (configureBot)
        {
            await ConfigureBotAsync();
        }

        return request;
    }

    private async Task<ApprovalRequest> GetRequestAsync(Guid id)
    {
        ApprovalRequest request = null!;
        await WithUnitOfWorkAsync(
            async () => request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(id)
        );
        return request;
    }

    private async Task<List<string>> GetAuditAsync()
    {
        List<AgentLog> logs = [];
        await WithUnitOfWorkAsync(
            async () => logs = await ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>().GetListAsync()
        );
        return logs.Select(x => x.Message).Where(x => x.StartsWith(AgentLogAuditPrefix.Value)).ToList();
    }

    private async Task ShouldBeUntouchedAsync(Guid requestId)
    {
        (await GetRequestAsync(requestId)).Status.ShouldBe(ApprovalRequestStatus.Pending);
        (await GetAuditAsync()).ShouldBeEmpty();
    }

    private sealed record SentMessage(long ChatId, int MessageId, string Text, string ApproveData, string RejectData);

    private sealed record SentPrompt(long ChatId, int MessageId, string Text);

    private sealed class FakeTelegramHandler : HttpMessageHandler
    {
        private readonly Queue<object> _updates = new();
        private int _messageId = 100;
        private int _updateId;

        public List<SentMessage> Sent { get; } = [];

        public List<SentPrompt> Prompts { get; } = [];

        public List<string> Answers { get; } = [];

        public int Calls { get; private set; }

        public void Press(string data, long userId, long chatId, int messageId) =>
            _updates.Enqueue(
                new
                {
                    update_id = ++_updateId,
                    callback_query = new
                    {
                        id = $"callback-{_updateId}",
                        from = new { id = userId, is_bot = false, first_name = "test" },
                        chat_instance = "instance",
                        data,
                        message = Message(chatId, messageId)
                    }
                }
            );

        public void Reply(string text, long userId, long chatId, int replyToMessageId) =>
            _updates.Enqueue(
                new
                {
                    update_id = ++_updateId,
                    message = new
                    {
                        message_id = ++_messageId,
                        date = 1_700_000_000,
                        chat = new { id = chatId, type = "private" },
                        from = new { id = userId, is_bot = false, first_name = "test" },
                        text,
                        reply_to_message = Message(chatId, replyToMessageId)
                    }
                }
            );

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            object result = true;

            switch (request.RequestUri!.Segments.Last())
            {
                case "sendMessage":
                {
                    using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                    var chatId = body.RootElement.GetProperty("chat_id").GetInt64();
                    var text = body.RootElement.GetProperty("text").GetString()!;
                    var markup = body.RootElement.GetProperty("reply_markup");
                    var messageId = ++_messageId;

                    if (markup.TryGetProperty("force_reply", out _))
                    {
                        Prompts.Add(new SentPrompt(chatId, messageId, text));
                    }
                    else
                    {
                        var buttons = markup.GetProperty("inline_keyboard")[0];
                        Sent.Add(
                            new SentMessage(
                                chatId,
                                messageId,
                                text,
                                buttons[0].GetProperty("callback_data").GetString()!,
                                buttons[1].GetProperty("callback_data").GetString()!
                            )
                        );
                    }

                    result = Message(chatId, messageId);
                    break;
                }
                case "getUpdates":
                    result = _updates.ToArray();
                    _updates.Clear();
                    break;
                case "answerCallbackQuery":
                {
                    using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                    Answers.Add(body.RootElement.GetProperty("text").GetString()!);
                    break;
                }
                case "editMessageText":
                    result = Message(1, 1);
                    break;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { ok = true, result }), Encoding.UTF8, "application/json")
            };
        }

        private static object Message(long chatId, int messageId) =>
            new { message_id = messageId, date = 1_700_000_000, chat = new { id = chatId, type = "private" } };
    }
}