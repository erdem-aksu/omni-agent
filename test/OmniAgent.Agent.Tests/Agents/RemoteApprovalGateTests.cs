using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class RemoteApprovalGateTests : IDisposable
{
    private const string Token = "node-token";

    private readonly IApprovalAppService _approvalAppService = Substitute.For<IApprovalAppService>();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"omniagent-remote-approval-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void The_approval_gate_of_the_agent_should_replace_the_local_one()
    {
        var services = new ServiceCollection();

        services.AddType<LocalAgentApprovalGate>();
        services.AddType<RemoteApprovalGate>();

        services.Last(x => x.ServiceType == typeof(IAgentApprovalGate))
            .ImplementationType.ShouldBe(typeof(RemoteApprovalGate));
    }

    [Fact]
    public async Task Without_a_node_token_the_timeout_overload_should_refuse_and_not_call_the_server()
    {
        var gate = CreateGate(token: null);

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 30));

        exception.Message.ShouldContain("not connected to a server");
        await _approvalAppService.DidNotReceiveWithAnyArgs().CreateForClientAsync(default!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Without_a_node_token_the_configuration_overload_should_use_the_local_approval_files(string? token)
    {
        var gate = CreateGate(token);
        var configuration = new AgentPluginConfigurationDictionary
        {
            ["AllowedRoots"] = new List<string> { _root },
            ["ApprovalDirectory"] = Path.Combine(_root, "approvals"),
            ["ApprovalTimeoutSeconds"] = 1
        };

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync(configuration, "Delete file", "FileSystem"));

        exception.Message.ShouldNotContain("not connected to a server");
        await _approvalAppService.DidNotReceiveWithAnyArgs().CreateForClientAsync(default!);
        await _approvalAppService.DidNotReceiveWithAnyArgs().GetDecisionForClientAsync(default!);
    }

    [Fact]
    public async Task Approved_request_should_be_created_for_the_agent_and_let_the_action_run()
    {
        var agentId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();
        var gate = CreateGate(Token, agentId);
        ApprovalCreateDto? created = null;
        _approvalAppService.CreateForClientAsync(Arg.Do<ApprovalCreateDto>(x => created = x)).Returns(Guid.NewGuid());
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Approved));
        var before = DateTimeOffset.UtcNow;

        using var runScope = AgentRunContext.Begin(Guid.NewGuid(), ownerUserId: ownerUserId);

        await gate.EnsureApprovedAsync("Delete file", "FileSystem", 60);

        created.ShouldNotBeNull();
        created.Token.ShouldBe(Token);
        created.AgentId.ShouldBe(agentId);
        created.OwnerUserId.ShouldBe(ownerUserId);
        created.Action.ShouldBe("Delete file");
        created.PluginName.ShouldBe("FileSystem");
        created.AnswerRequired.ShouldBeFalse();
        created.ExternalId.ShouldNotBeNullOrWhiteSpace();
        created.ExpiresAtUtc.ShouldBeInRange(before.AddSeconds(59), DateTimeOffset.UtcNow.AddSeconds(61));
        await _approvalAppService.Received(1).GetDecisionForClientAsync(
            Arg.Is<ApprovalDecisionDto>(x => x.Token == Token && x.ExternalId == created.ExternalId)
        );
    }

    [Fact]
    public async Task Configuration_overload_should_default_to_five_minutes()
    {
        var gate = CreateGate(Token);
        ApprovalCreateDto? created = null;
        _approvalAppService.CreateForClientAsync(Arg.Do<ApprovalCreateDto>(x => created = x)).Returns(Guid.NewGuid());
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Approved));

        await gate.EnsureApprovedAsync(new AgentPluginConfigurationDictionary(), "Delete file", "FileSystem");

        created.ShouldNotBeNull().ExpiresAtUtc.ShouldBeInRange(DateTimeOffset.UtcNow.AddSeconds(295), DateTimeOffset.UtcNow.AddSeconds(301));
    }

    [Fact]
    public async Task Configuration_overload_should_honor_the_configured_timeout()
    {
        var gate = CreateGate(Token);
        ApprovalCreateDto? created = null;
        _approvalAppService.CreateForClientAsync(Arg.Do<ApprovalCreateDto>(x => created = x)).Returns(Guid.NewGuid());
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Approved));

        await gate.EnsureApprovedAsync(
            new AgentPluginConfigurationDictionary { ["ApprovalTimeoutSeconds"] = 90 },
            "Delete file",
            "FileSystem"
        );

        created.ShouldNotBeNull().ExpiresAtUtc.ShouldBeInRange(DateTimeOffset.UtcNow.AddSeconds(85), DateTimeOffset.UtcNow.AddSeconds(91));
    }

    [Fact]
    public async Task Rejected_request_should_stop_the_action()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Rejected));

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 60));

        exception.Message.ShouldBe("Action was rejected by the approver: Delete file");
    }

    [Theory]
    [InlineData(ApprovalRequestStatus.Rejected, 1)]
    [InlineData(ApprovalRequestStatus.Expired, 2)]
    public async Task Only_a_rejected_action_should_not_be_asked_again_in_the_same_run(ApprovalRequestStatus status, int expectedRequests)
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(status));

        using (AgentRunContext.Begin(Guid.NewGuid(), new AgentRunTracker(AgentRunBudget.Unlimited)))
        {
            await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 60));
            await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 60));
        }

        await _approvalAppService.Received(expectedRequests).CreateForClientAsync(Arg.Any<ApprovalCreateDto>());
    }

    [Fact]
    public async Task A_rejected_action_should_be_asked_again_in_a_new_run()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Rejected));

        for (var run = 0; run < 2; run++)
        {
            using var scope = AgentRunContext.Begin(Guid.NewGuid(), new AgentRunTracker(AgentRunBudget.Unlimited));

            await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 60));
        }

        await _approvalAppService.Received(2).CreateForClientAsync(Arg.Any<ApprovalCreateDto>());
    }

    [Fact]
    public async Task Decision_should_be_polled_until_it_is_no_longer_pending()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>())
            .Returns(Decision(ApprovalRequestStatus.Pending), Decision(ApprovalRequestStatus.Approved));

        await gate.EnsureApprovedAsync("Delete file", "FileSystem", 60);

        await _approvalAppService.Received(2).GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>());
    }

    [Fact]
    public async Task Unanswered_request_should_time_out_with_a_clear_message()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Pending));

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 0));

        exception.Message.ShouldBe("Approval timed out after 1s: Delete file");
    }

    [Fact]
    public async Task Expired_request_should_be_reported_as_timed_out()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Expired));

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 60));

        exception.Message.ShouldBe("Approval timed out after 60s: Delete file");
    }

    [Fact]
    public async Task Chat_should_be_told_when_the_request_opens_and_how_it_was_decided()
    {
        var gate = CreateGate(Token);
        var notifications = new List<bool?>();
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>()).Returns(Decision(ApprovalRequestStatus.Rejected));

        using (ChatApprovalNotifier.Begin(
                   approved =>
                   {
                       notifications.Add(approved);

                       return Task.CompletedTask;
                   }
               ))
        {
            await Should.ThrowAsync<ArgumentException>(() => gate.EnsureApprovedAsync("Delete file", "FileSystem", 60));
        }

        notifications.ShouldBe([null, false]);
    }

    [Fact]
    public async Task Answered_request_should_return_the_answer_of_the_approver()
    {
        var gate = CreateGate(Token);
        ApprovalCreateDto? created = null;
        _approvalAppService.CreateForClientAsync(Arg.Do<ApprovalCreateDto>(x => created = x)).Returns(Guid.NewGuid());
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>())
            .Returns(Decision(ApprovalRequestStatus.Approved, "the answer"));

        var answer = await gate.EnsureAnsweredAsync("What is the name?", "Automation", 60);

        answer.ShouldBe("the answer");
        created.ShouldNotBeNull().AnswerRequired.ShouldBeTrue();
    }

    [Fact]
    public async Task Answered_request_should_stop_when_rejected()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>())
            .Returns(Decision(ApprovalRequestStatus.Rejected));

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureAnsweredAsync("What is the name?", "Automation", 60));

        exception.Message.ShouldBe("The request was rejected by the approver: What is the name?");
    }

    [Fact]
    public async Task Answered_request_should_time_out_when_expired()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>())
            .Returns(Decision(ApprovalRequestStatus.Expired));

        var exception = await Should.ThrowAsync<ArgumentException>(() => gate.EnsureAnsweredAsync("What is the name?", "Automation", 60));

        exception.Message.ShouldBe("Approval timed out after 60s: What is the name?");
    }

    [Fact]
    public async Task Answered_request_should_return_null_when_approved_without_an_answer()
    {
        var gate = CreateGate(Token);
        _approvalAppService.GetDecisionForClientAsync(Arg.Any<ApprovalDecisionDto>())
            .Returns(Decision(ApprovalRequestStatus.Approved));

        var answer = await gate.EnsureAnsweredAsync("What is the name?", "Automation", 60);

        answer.ShouldBeNull();
    }

    private static ApprovalClientDecisionDto Decision(ApprovalRequestStatus status, string? answer = null) =>
        new() { Status = status, Answer = answer };

    private RemoteApprovalGate CreateGate(string? token, Guid? agentId = null) =>
        new(
            _approvalAppService,
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Agent:NodeToken"] = token,
                        ["Agent:Id"] = (agentId ?? Guid.NewGuid()).ToString()
                    }
                )
                .Build(),
            new LocalAgentApprovalGate()
        );
}