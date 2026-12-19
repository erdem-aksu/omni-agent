using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents.Execution;

public class AutomationExecutionResult
{
    public bool Success { get; set; }

    public AutomationRunStatus Status { get; set; }

    public int CompletedSteps { get; set; }

    public int TotalSteps { get; set; }

    public string? Message { get; set; }

    public string? ErrorMessage { get; set; }

    public List<StepExecutionResult> StepResults { get; set; } = [];

    public TimeSpan TotalDuration { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public static AutomationExecutionResult CreateSuccess(List<StepExecutionResult> stepResults, string? message = null)
    {
        return new AutomationExecutionResult
        {
            Success = true,
            Status = AutomationRunStatus.Completed,
            CompletedSteps = stepResults.Count(r => r.Success),
            TotalSteps = stepResults.Count,
            Message = message,
            StepResults = stepResults,
            TotalDuration = TimeSpan.FromMilliseconds(stepResults.Sum(r => r.Duration.TotalMilliseconds)),
            EndTime = DateTime.UtcNow
        };
    }

    public static AutomationExecutionResult CreateFailure(List<StepExecutionResult> stepResults, string? message = null)
    {
        return new AutomationExecutionResult
        {
            Success = false,
            Status = AutomationRunStatus.Failed,
            CompletedSteps = stepResults.Count(r => r.Success),
            TotalSteps = stepResults.Count,
            Message = message,
            StepResults = stepResults,
            TotalDuration = TimeSpan.FromMilliseconds(stepResults.Sum(r => r.Duration.TotalMilliseconds)),
            EndTime = DateTime.UtcNow
        };
    }
}