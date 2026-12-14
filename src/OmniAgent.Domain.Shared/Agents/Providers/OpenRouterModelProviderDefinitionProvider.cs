namespace OmniAgent.Agents.Providers;

public class OpenRouterModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.OpenRouter,
            DisplayName = LS("Enum:AgentModelProviderType.OpenRouter"),
            Modalities = AgentModelModality.Language,
            DefaultEndpoint = "https://openrouter.ai/api/v1"
        });
    }
}