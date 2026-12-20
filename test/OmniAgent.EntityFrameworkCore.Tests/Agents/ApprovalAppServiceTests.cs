using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Chats;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class ApprovalAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IApprovalAppService ApprovalService => ServiceProvider.GetRequiredService<IApprovalAppService>();

    [Fact]
    public async Task GetPendingGridPagedList_Should_Page_Pending_Requests_With_Names()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();

                var older = await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now.AddMinutes(-2), now.AddMinutes(5));
                var newer = await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now.AddMinutes(-1), now.AddMinutes(5));
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now.AddMinutes(-3), now.AddMinutes(-1));
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Approved, now.AddMinutes(-4), now.AddMinutes(5));

                var filter = new GridPagedResultRequestDto
                {
                    Top = 1,
                    Filters =
                    [
                        new GridPagedResultRequestDto.GridFilterDescriptor
                        {
                            Property = nameof(ApprovalRequestDto.AgentName),
                            FilterOperator = GridPagedResultRequestDto.GridFilterOperator.Equals,
                            FilterValue = agent.Name
                        }
                    ]
                };

                var first = await ApprovalService.GetPendingGridPagedListAsync(filter);

                first.Total.ShouldBe(2);
                var item = first.Data.ShouldHaveSingleItem();
                item.Id.ShouldBe(older.Id);
                item.AgentName.ShouldBe(agent.Name);
                item.NodeName.ShouldBe(node.Name);

                filter.Skip = 1;

                (await ApprovalService.GetPendingGridPagedListAsync(filter)).Data.ShouldHaveSingleItem().Id.ShouldBe(newer.Id);
            }
        );
    }

    [Fact]
    public async Task GetPendingByChatSession_Should_Return_Only_That_Sessions_Requests()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                var session = await ServiceProvider.GetRequiredService<IRepository<ChatSession, Guid>>().InsertAsync(
                    new ChatSession(Guid.NewGuid()) { UserId = CurrentUserId, AgentId = agent.Id, Mode = ChatSessionMode.Direct },
                    autoSave: true
                );

                var inChat = await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5), session.Id);
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5));
                await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Rejected, now, now.AddMinutes(5), session.Id);

                (await ApprovalService.GetPendingByChatSessionAsync(session.Id)).ShouldHaveSingleItem().Id.ShouldBe(inChat.Id);
            }
        );
    }

    [Fact]
    public async Task Decide_Should_Close_The_Request_Once()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        await WithUnitOfWorkAsync(
            () => Should.ThrowAsync<UserFriendlyException>(
                () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = false })
            )
        );

        await WithUnitOfWorkAsync(
            async () => (await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId))
                .Status.ShouldBe(ApprovalRequestStatus.Approved)
        );
    }

    [Fact]
    public async Task Decide_Should_Require_An_Answer_When_The_Request_Asks_For_One()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5), answerRequired: true)).Id;
            }
        );

        await WithUnitOfWorkAsync(
            () => Should.ThrowAsync<UserFriendlyException>(
                () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true })
            )
        );

        await WithUnitOfWorkAsync(
            () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true, Answer = "the answer" })
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);
                request.Status.ShouldBe(ApprovalRequestStatus.Approved);
                request.Answer.ShouldBe("the answer");
            }
        );
    }

    [Fact]
    public async Task Rejecting_Should_Not_Require_An_Answer()
    {
        var requestId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5), answerRequired: true)).Id;
            }
        );

        await WithUnitOfWorkAsync(
            () => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = false })
        );

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);
                request.Status.ShouldBe(ApprovalRequestStatus.Rejected);
                request.Answer.ShouldBeNull();
            }
        );
    }

    [Fact]
    public async Task Decide_Should_Record_The_Decider_And_The_Utc_Decision_Time()
    {
        var requestId = Guid.Empty;
        var agentId = Guid.Empty;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var now = ServiceProvider.GetRequiredService<IClock>().Now;
                var (agent, node) = await CreateAgentAsync();
                agentId = agent.Id;
                requestId = (await InsertRequestAsync(agent.Id, node.Id, ApprovalRequestStatus.Pending, now, now.AddMinutes(5))).Id;
            }
        );

        var before = ServiceProvider.GetRequiredService<IClock>().Now;

        await WithUnitOfWorkAsync(() => ApprovalService.DecideAsync(new ApprovalDecideDto { Id = requestId, Approved = true }));

        var after = ServiceProvider.GetRequiredService<IClock>().Now;

        await WithUnitOfWorkAsync(
            async () =>
            {
                var request = await ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().GetAsync(requestId);

                request.Status.ShouldBe(ApprovalRequestStatus.Approved);
                request.DecidedById.ShouldBe(CurrentUserId);
                request.DecidedAtUtc.ShouldNotBeNull();
                var decidedAt = request.DecidedAtUtc.Value;
                decidedAt.Kind.ShouldBe(DateTimeKind.Utc);
                decidedAt.ShouldBeGreaterThanOrEqualTo(before);
                decidedAt.ShouldBeLessThanOrEqualTo(after);

                var log = (await ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>()
                        .GetListAsync(x => x.AgentId == agentId))
                    .ShouldHaveSingleItem();
                log.Message.ShouldBe($"{AgentLogAuditPrefix.Value} admin approved: Delete 'file'");
            }
        );
    }

    private async Task<(Agent Agent, Node Node)> CreateAgentAsync()
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == CurrentUserId))
        {
            await userRepository.InsertAsync(new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local"), autoSave: true);
        }

        var node = new Node { Name = $"node-{Guid.NewGuid():N}", Host = "localhost", Config = "{}", MaxAgents = 10 };
        await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

        var agent = new Agent(Guid.NewGuid())
        {
            UserId = CurrentUserId,
            NodeId = node.Id,
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "1.0.0",
            ModelConfig = new AgentModelConfig(Guid.NewGuid()) { Type = "test", Model = "test" }
        };
        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return (agent, node);
    }

    private Task<ApprovalRequest> InsertRequestAsync(
        Guid agentId,
        Guid nodeId,
        ApprovalRequestStatus status,
        DateTime requestedAtUtc,
        DateTime expiresAtUtc,
        Guid? chatSessionId = null,
        bool answerRequired = false) =>
        ServiceProvider.GetRequiredService<IRepository<ApprovalRequest, Guid>>().InsertAsync(
            new ApprovalRequest
            {
                ExternalId = Guid.NewGuid().ToString("N"),
                AgentId = agentId,
                NodeId = nodeId,
                ChatSessionId = chatSessionId,
                PluginName = "FileSystem",
                Action = "Delete 'file'",
                AnswerRequired = answerRequired,
                Status = status,
                RequestedAtUtc = requestedAtUtc,
                ExpiresAtUtc = expiresAtUtc
            },
            autoSave: true
        );
}