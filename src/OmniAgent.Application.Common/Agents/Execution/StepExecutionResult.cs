using System;
using System.Collections.Generic;
using Microsoft.SemanticKernel.ChatCompletion;

namespace OmniAgent.Agents.Execution;

public class StepExecutionResult
{
    public bool Success { get; set; }

    public bool Skipped { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public TimeSpan Duration { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public int RetryCount { get; set; }

    public bool SideEffectCompleted { get; set; }

    public bool SideEffectsReplayable { get; set; }

    public List<Guid> ChildRunIds { get; set; } = [];

    public ChatHistory? ChatHistory { get; set; }

    public List<string> ToolsUsed { get; set; } = [];

    /// <summary>
    /// Set by a loop end step: true when the loop is finished, false when another iteration is due.
    /// </summary>
    public bool? LoopCompleted { get; set; }

    public static StepExecutionResult CreateSuccess(string? result = null, TimeSpan? duration = null)
    {
        return new StepExecutionResult
        {
            Success = true,
            Skipped = false,
            Result = result,
            Duration = duration ?? TimeSpan.Zero,
            EndTime = DateTime.UtcNow,
            RetryCount = 0,
            ToolsUsed = []
        };
    }

    public static StepExecutionResult CreateFailure(string errorMessage, TimeSpan? duration = null)
    {
        return new StepExecutionResult
        {
            Success = false,
            Skipped = false,
            ErrorMessage = errorMessage,
            Duration = duration ?? TimeSpan.Zero,
            EndTime = DateTime.UtcNow,
            RetryCount = 0,
            ToolsUsed = []
        };
    }

    public static StepExecutionResult CreateSkipped(string? reason = null)
    {
        return new StepExecutionResult
        {
            Success = false,
            Skipped = true,
            ErrorMessage = reason ?? "Step was skipped",
            Duration = TimeSpan.Zero,
            EndTime = DateTime.UtcNow,
            RetryCount = 0,
            ToolsUsed = []
        };
    }
}