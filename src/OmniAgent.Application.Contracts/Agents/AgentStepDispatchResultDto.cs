using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentStepDispatchResultDto
{
    public Guid RunId { get; set; }

    public bool Success { get; set; }

    public bool Skipped { get; set; }

    public AgentRunStatus Status { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public TimeSpan Duration { get; set; }

    public int RetryCount { get; set; }

    public bool SideEffectCompleted { get; set; }

    public bool Busy { get; set; }

    public List<string> ToolsUsed { get; set; } = [];

    public bool? LoopCompleted { get; set; }

    public static AgentStepDispatchResultDto CreateBusy(Guid runId, string errorMessage) =>
        new()
        {
            RunId = runId,
            Status = AgentRunStatus.Running,
            Busy = true,
            ErrorMessage = errorMessage
        };

    public static AgentStepDispatchResultDto CreateError(
        Guid runId,
        string errorMessage,
        AgentRunStatus status = AgentRunStatus.Failed) =>
        new()
        {
            RunId = runId,
            Status = status,
            ErrorMessage = errorMessage
        };
}