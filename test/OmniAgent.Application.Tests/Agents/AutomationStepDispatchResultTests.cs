using System;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationStepDispatchResultTests
{
    [Fact]
    public void A_successful_step_result_should_map_to_completed()
    {
        var result = AutomationStepDispatchResult.FromStepResult(
            new AgentStepDispatchResultDto { Success = true, Status = AgentRunStatus.Completed, Result = "done" }
        );

        result.Status.ShouldBe(AutomationStepDispatchStatus.Completed);
        result.StepResult.ShouldNotBeNull().Result.ShouldBe("done");
    }

    [Fact]
    public void A_skipped_step_result_should_map_to_completed()
    {
        var result = AutomationStepDispatchResult.FromStepResult(
            new AgentStepDispatchResultDto { Skipped = true, Status = AgentRunStatus.Completed }
        );

        result.Status.ShouldBe(AutomationStepDispatchStatus.Completed);
    }

    [Fact]
    public void A_failed_step_result_should_map_to_failed()
    {
        var result = AutomationStepDispatchResult.FromStepResult(
            new AgentStepDispatchResultDto { Success = false, Status = AgentRunStatus.Failed, ErrorMessage = "boom" }
        );

        result.Status.ShouldBe(AutomationStepDispatchStatus.Failed);
        result.ErrorMessage.ShouldBe("boom");
    }

    [Fact]
    public void A_cancelled_step_result_should_map_to_cancelled()
    {
        var result = AutomationStepDispatchResult.FromStepResult(
            new AgentStepDispatchResultDto { Status = AgentRunStatus.Cancelled }
        );

        result.Status.ShouldBe(AutomationStepDispatchStatus.Cancelled);
    }

    [Fact]
    public void A_busy_step_result_should_map_to_busy()
    {
        var result = AutomationStepDispatchResult.FromStepResult(
            AgentStepDispatchResultDto.CreateBusy(Guid.NewGuid(), "busy")
        );

        result.Status.ShouldBe(AutomationStepDispatchStatus.Busy);
    }

    [Fact]
    public void A_dispatch_exception_should_map_to_failed_with_its_message()
    {
        var result = AutomationStepDispatchResult.FromError(new InvalidOperationException("connection lost"));

        result.Status.ShouldBe(AutomationStepDispatchStatus.Failed);
        result.ErrorMessage.ShouldBe("connection lost");
    }
}