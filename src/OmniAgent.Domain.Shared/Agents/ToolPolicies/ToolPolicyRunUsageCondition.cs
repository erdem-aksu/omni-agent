namespace OmniAgent.Agents.ToolPolicies;

public class ToolPolicyRunUsageCondition
{
    public int? MinToolCalls { get; set; }

    public long? MinTokens { get; set; }
}