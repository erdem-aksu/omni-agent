using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

/// <summary>
/// A non-persisted description of the steps and run defaults of a built-in run, such as chat.
/// The key is stored on every run started from it.
/// </summary>
public class AutomationTemplate
{
    public required string Key { get; set; }

    public required string Name { get; set; }

    public StepExecutionMode StepMode { get; set; }

    public TimeSpan? Timeout { get; set; }

    public long? MaxTokens { get; set; }

    public int? MaxToolCalls { get; set; }

    public int? MaxModelRequestsPerStep { get; set; }

    public List<AutomationStep> Steps { get; set; } = [];

    public static AutomationTemplate SingleAiStep(string key, string name, string description, Guid agentId) =>
        new()
        {
            Key = key,
            Name = name,
            StepMode = StepExecutionMode.Sequential,
            Steps =
            [
                new AutomationStep
                {
                    Order = 1,
                    TargetAgentId = agentId,
                    Name = name,
                    Description = description,
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            ]
        };
}