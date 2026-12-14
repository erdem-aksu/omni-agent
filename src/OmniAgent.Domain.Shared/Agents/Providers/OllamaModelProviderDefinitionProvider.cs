namespace OmniAgent.Agents.Providers;

public class OllamaModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.Ollama,
            DisplayName = LS("Enum:AgentModelProviderType.Ollama"),
            Modalities = AgentModelModality.Language | AgentModelModality.Embedding,
            DefaultEndpoint = "http://localhost:11434"
        });
    }
}