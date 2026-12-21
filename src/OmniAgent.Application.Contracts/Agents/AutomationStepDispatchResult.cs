using System;

namespace OmniAgent.Agents;

public enum AutomationStepDispatchStatus
{
    Completed = 0,
    Failed = 1,
    TargetOffline = 2,
    Busy = 3,
    Cancelled = 4
}

public class AutomationStepDispatchResult
{
    public AutomationStepDispatchStatus Status { get; set; }

    public AgentStepDispatchResultDto? StepResult { get; set; }

    public string? ErrorMessage { get; set; }

    public static AutomationStepDispatchResult TargetOffline() =>
        new() { Status = AutomationStepDispatchStatus.TargetOffline };

    public static AutomationStepDispatchResult Busy() =>
        new() { Status = AutomationStepDispatchStatus.Busy };

    public static AutomationStepDispatchResult FromStepResult(AgentStepDispatchResultDto result) =>
        new()
        {
            Status = result.Busy
                ? AutomationStepDispatchStatus.Busy
                : result.Success || result.Skipped
                    ? AutomationStepDispatchStatus.Completed
                    : result.Status == AgentRunStatus.Cancelled
                        ? AutomationStepDispatchStatus.Cancelled
                        : AutomationStepDispatchStatus.Failed,
            StepResult = result,
            ErrorMessage = result.ErrorMessage
        };

    public static AutomationStepDispatchResult FromError(Exception exception) =>
        new()
        {
            Status = AutomationStepDispatchStatus.Failed,
            ErrorMessage = exception.Message
        };
}