using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationStep
{
    public int Order { get; set; }

    public Guid? TargetAgentId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Action { get; set; }

    public List<AutomationStepParameter> Parameters { get; set; } = [];

    public List<int> Dependencies { get; set; } = [];

    public AutomationStepExecutionType ExecutionType { get; set; } = AutomationStepExecutionType.Direct;

    public string? ForEachItems { get; set; }

    public int? MaxConcurrency { get; set; }

    public string? Condition { get; set; }

    public bool IsConditionAIAssisted { get; set; }

    public int? TimeoutSeconds { get; set; }

    public AutomationStepErrorPolicy ErrorPolicy { get; set; }

    public int? CompensateStepOrder { get; set; }

    public int? LoopEndOrder { get; set; }

    public int? MaxIterations { get; set; }

    public string? UntilCondition { get; set; }

    public int? WaitSeconds { get; set; }

    public string? WaitUntilCondition { get; set; }

    public int? WaitTimeoutSeconds { get; set; }

    public string? GoalCondition { get; set; }

    public int? MaxGoalRounds { get; set; }
}