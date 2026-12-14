namespace OmniAgent.Agents.Providers;

public class AnthropicModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.Anthropic,
            ContextLength = 200000,
            DisplayName = LS("Enum:AgentModelProviderType.Anthropic"),
            Modalities = AgentModelModality.Language
        });
    }
}