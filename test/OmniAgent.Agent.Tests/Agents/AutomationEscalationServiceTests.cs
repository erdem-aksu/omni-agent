using System;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationEscalationServiceTests
{
    private readonly IAgentApprovalGate _approvalGate = Substitute.For<IAgentApprovalGate>();
    private readonly AutomationEscalationService _service;

    public AutomationEscalationServiceTests() =>
        _service = new AutomationEscalationService(_approvalGate, new AutomationStepPromptBuilder());

    [Fact]
    public async Task Acknowledged_escalation_should_succeed()
    {
        _approvalGate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns(Task.CompletedTask);

        var result = await ExecuteAsync();

        result.Success.ShouldBeTrue();
        result.Result.ShouldBe("The owner acknowledged the escalation.");
        await _approvalGate.Received(1).EnsureApprovedAsync(
            Arg.Is<string>(x => x.Contains("Escalation from automation 'Nightly'") && x.Contains("Disk is full")),
            "Automation",
            300
        );
    }

    [Fact]
    public async Task Rejected_escalation_should_fail_with_the_rejection_reason()
    {
        _approvalGate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(Task.FromException(new ArgumentException("Action was rejected by the approver: Disk is full")));

        var result = await ExecuteAsync();

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("Action was rejected by the approver: Disk is full");
    }

    [Fact]
    public async Task Timed_out_escalation_should_fail_with_the_timeout_reason()
    {
        _approvalGate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(Task.FromException(new ArgumentException("Approval timed out after 300s: Disk is full")));

        var result = await ExecuteAsync();

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("Approval timed out after 300s: Disk is full");
    }

    [Fact]
    public async Task For_each_item_should_be_rendered_into_the_description()
    {
        _approvalGate.EnsureApprovedAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns(Task.CompletedTask);

        var result = await ExecuteAsync(
            "Handle {{ItemText}} ({{ItemNumber}} of {{ItemCount}})",
            new AutomationStepIteration(1, 3, "b", "b")
        );

        result.Success.ShouldBeTrue();
        await _approvalGate.Received(1).EnsureApprovedAsync(
            Arg.Is<string>(x => x.Contains("Handle b (2 of 3)")),
            "Automation",
            300
        );
    }

    private Task<StepExecutionResult> ExecuteAsync(
        string? description = "Disk is full",
        AutomationStepIteration? iteration = null) =>
        _service.ExecuteStepAsync(
            new AutomationStepDto { Order = 1, Name = "Escalate", Description = description },
            new AutomationExecutionContext
            {
                Automation = new AutomationDto { Name = "Nightly", Description = "Runs" },
                Agent = new AgentDto { Name = "Bot", Description = "Bot" }
            },
            CancellationToken.None,
            iteration
        );
}