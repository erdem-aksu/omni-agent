namespace OmniAgent.Agents.Plugins;

public sealed record AgentRunBudget(long? MaxTokens, int? MaxToolCalls)
{
    public static AgentRunBudget Unlimited { get; } = new(null, null);
}