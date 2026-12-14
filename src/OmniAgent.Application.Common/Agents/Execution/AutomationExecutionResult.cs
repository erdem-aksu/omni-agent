using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents.Execution;

public class AutomationExecutionResult
{
    public bool Success { get; set; }

    public int CompletedSteps { get; set; }

    public int TotalSteps { get; set; }

    public string? Message { get; set; }

    public List<StepExecutionResult> StepResults { get; set; } = [];

    public TimeSpan TotalDuration { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public bool IsPartialSuccess => CompletedSteps > 0 && CompletedSteps < TotalSteps;

    public double SuccessRate => TotalSteps > 0 ? (double) CompletedSteps / TotalSteps : 0;

    public static AutomationExecutionResult CreateSuccess(List<StepExecutionResult> stepResults, string? message = null)
    {
        return new AutomationExecutionResult
        {
            Success = true,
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
            CompletedSteps = stepResults.Count(r => r.Success),
            TotalSteps = stepResults.Count,
            Message = message,
            StepResults = stepResults,
            TotalDuration = TimeSpan.FromMilliseconds(stepResults.Sum(r => r.Duration.TotalMilliseconds)),
            EndTime = DateTime.UtcNow
        };
    }
}