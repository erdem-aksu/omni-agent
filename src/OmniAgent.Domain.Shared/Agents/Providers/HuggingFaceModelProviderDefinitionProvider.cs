namespace OmniAgent.Agents.Providers;

public class HuggingFaceModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.HuggingFace,
            DisplayName = LS("Enum:AgentModelProviderType.HuggingFace"),
            Modalities = AgentModelModality.Language | AgentModelModality.Image | AgentModelModality.Embedding,
            Fields =
            [
                new() { Name = AgentModelExtraKeys.ImageWidth, Modality = AgentModelModality.Image, Type = "int", Label = "Width", Min = 1, Max = 4096 },
                new() { Name = AgentModelExtraKeys.ImageHeight, Modality = AgentModelModality.Image, Type = "int", Label = "Height", Min = 1, Max = 4096 }
            ]
        });
    }
}
