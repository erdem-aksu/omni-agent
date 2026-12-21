using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents;

public class AutomationStepDto
{
    public int Order { get; set; }

    public Guid? TargetAgentId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public string? Action { get; set; }

    public List<AutomationStepParameterDto> Parameters { get; set; } = [];

    public List<int> Dependencies { get; set; } = [];

    public AgentStepStatus Status { get; set; }

    public AutomationStepExecutionType ExecutionType { get; set; }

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

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public int RetryCount { get; set; }

    public AutomationStepDto Clone() =>
        new()
        {
            Order = Order,
            TargetAgentId = TargetAgentId,
            Name = Name,
            Description = Description,
            Action = Action,
            Parameters = Parameters.Select(
                    x => new AutomationStepParameterDto
                    {
                        Name = x.Name,
                        Value = x.Value,
                        IsTemplate = x.IsTemplate
                    }
                )
                .ToList(),
            Dependencies = [.. Dependencies],
            Status = Status,
            ExecutionType = ExecutionType,
            ForEachItems = ForEachItems,
            MaxConcurrency = MaxConcurrency,
            Condition = Condition,
            IsConditionAIAssisted = IsConditionAIAssisted,
            Result = Result,
            ErrorMessage = ErrorMessage,
            StartTime = StartTime,
            EndTime = EndTime,
            RetryCount = RetryCount,
            TimeoutSeconds = TimeoutSeconds,
            ErrorPolicy = ErrorPolicy,
            CompensateStepOrder = CompensateStepOrder,
            LoopEndOrder = LoopEndOrder,
            MaxIterations = MaxIterations,
            UntilCondition = UntilCondition,
            WaitSeconds = WaitSeconds,
            WaitUntilCondition = WaitUntilCondition,
            WaitTimeoutSeconds = WaitTimeoutSeconds,
            GoalCondition = GoalCondition,
            MaxGoalRounds = MaxGoalRounds
        };
}