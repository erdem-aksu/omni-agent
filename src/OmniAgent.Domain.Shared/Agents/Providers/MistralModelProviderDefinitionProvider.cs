namespace OmniAgent.Agents.Providers;

public class MistralModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.Mistral,
            ContextLength = 128000,
            DisplayName = LS("Enum:AgentModelProviderType.Mistral"),
            Modalities = AgentModelModality.Language | AgentModelModality.Embedding
        });
    }
}