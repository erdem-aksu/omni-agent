namespace OmniAgent.Agents.Plugins;

public sealed record AutomationRunBudget(long? MaxTokens, int? MaxToolCalls)
{
    public static AutomationRunBudget Unlimited { get; } = new(null, null);
}