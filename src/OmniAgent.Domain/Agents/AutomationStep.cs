using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationStep
{
    public int Order { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Action { get; set; }

    public List<AutomationStepParameter> Parameters { get; set; } = [];

    public List<int> Dependencies { get; set; } = [];

    public AutomationStepStatus Status { get; set; } = AutomationStepStatus.Pending;

    public AutomationStepExecutionType ExecutionType { get; set; } = AutomationStepExecutionType.Direct;

    public string? Condition { get; set; }

    public bool IsConditionAIAssisted { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public int RetryCount { get; set; }
}