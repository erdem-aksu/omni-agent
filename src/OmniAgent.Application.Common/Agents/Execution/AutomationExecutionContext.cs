using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents.Execution;

public class AutomationExecutionContext
{
    public Guid RunId { get; set; } = Guid.NewGuid();

    public AutomationRunTracker? RunTracker { get; set; }

    public Kernel Kernel { get; set; } = null!;

    public AutomationDto Automation { get; set; } = null!;

    public AgentDto Agent { get; set; } = null!;

    public ConcurrentDictionary<int, StepExecutionResult> StepResults { get; set; } = new();

    public List<AutomationLoopFrame> LoopStack { get; } = [];

    public List<AutomationLoopIteration> LoopIterations { get; } = [];

    public HashSet<int> ResumedStepOrders { get; } = [];

    public Dictionary<string, object?> GlobalContext { get; set; } = new();

    public Dictionary<string, object?> UserContext { get; set; } = new();

    public DateTime ExecutionStartTime { get; set; } = DateTime.UtcNow;

    public bool IsDryRun { get; set; }

    public bool TimedOut { get; set; }

    public int CurrentStepIndex { get; set; }

    public int TotalAIInteractions { get; set; }

    public int TotalToolCalls { get; set; }

    public void AddResumedStepResult(int order, StepExecutionResult result)
    {
        StepResults[order] = result;
        ResumedStepOrders.Add(order);
    }
}