namespace OmniAgent.Agents.ToolPolicies;

public class ToolPolicyArgumentCondition
{
    public string ArgumentName { get; set; } = null!;

    public ToolPolicyOperator Operator { get; set; }

    public string Value { get; set; } = null!;
}