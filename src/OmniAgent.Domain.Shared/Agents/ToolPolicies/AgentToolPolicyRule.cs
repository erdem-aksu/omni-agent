using System;

namespace OmniAgent.Agents.ToolPolicies;

public class AgentToolPolicyRule
{
    public Guid Id { get; set; }

    public string? Name { get; set; }

    public bool IsEnabled { get; set; } = true;

    public string PluginName { get; set; } = "*";

    public string FunctionName { get; set; } = "*";

    public ToolPolicyArgumentCondition? Condition { get; set; }

    public ToolPolicyTimeWindow? TimeWindow { get; set; }

    public ToolPolicyRunUsageCondition? RunUsage { get; set; }

    public ToolPolicyEffect Effect { get; set; }
}