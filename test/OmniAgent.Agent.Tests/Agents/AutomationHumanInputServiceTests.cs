using System;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationHumanInputServiceTests
{
    private readonly IAgentApprovalGate _approvalGate = Substitute.For<IAgentApprovalGate>();
    private readonly AutomationHumanInputService _service;

    public AutomationHumanInputServiceTests() =>
        _service = new AutomationHumanInputService(_approvalGate, new AutomationStepPromptBuilder());

    [Fact]
    public async Task Answer_should_be_returned_as_the_step_result()
    {
        _approvalGate.EnsureAnsweredAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>()).Returns("42");

        var result = await ExecuteAsync();

        result.Success.ShouldBeTrue();
        result.Result.ShouldBe("42");
        await _approvalGate.Received(1).EnsureAnsweredAsync(
            Arg.Is<string>(x => x.Contains("Input needed from automation 'Nightly'") && x.Contains("Which number?")),
            "Automation",
            300
        );
    }

    [Fact]
    public async Task Approved_request_without_an_answer_should_fail()
    {
        _approvalGate.EnsureAnsweredAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(Task.FromResult<string?>(null));

        var result = await ExecuteAsync();

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("The request was approved without an answer.");
    }

    [Fact]
    public async Task Rejected_request_should_fail_with_the_rejection_reason()
    {
        _approvalGate.EnsureAnsweredAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(Task.FromException<string?>(new ArgumentException("The request was rejected by the approver: Which number?")));

        var result = await ExecuteAsync();

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("The request was rejected by the approver: Which number?");
    }

    [Fact]
    public async Task Cancelled_request_should_stop_waiting()
    {
        _approvalGate.EnsureAnsweredAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<int>())
            .Returns(new TaskCompletionSource<string?>().Task);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Should.ThrowAsync<OperationCanceledException>(() => ExecuteAsync(cancellation.Token));
    }

    private Task<StepExecutionResult> ExecuteAsync(CancellationToken cancellationToken = default) =>
        _service.ExecuteStepAsync(
            new AutomationStepDto { Order = 1, Name = "Ask", Description = "Which number?" },
            new AutomationExecutionContext
            {
                Automation = new AutomationDto { Name = "Nightly", Description = "Runs" },
                Agent = new AgentDto { Name = "Bot", Description = "Bot" }
            },
            cancellationToken
        );
}