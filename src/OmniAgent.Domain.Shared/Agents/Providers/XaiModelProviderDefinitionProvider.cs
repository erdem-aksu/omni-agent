namespace OmniAgent.Agents.Providers;

public class XaiModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.Xai,
            ContextLength = 128000,
            DisplayName = LS("Enum:AgentModelProviderType.Xai"),
            Modalities = AgentModelModality.Language | AgentModelModality.Image,
            DefaultEndpoint = "https://api.x.ai/v1",
            Fields =
            [
                new() { Name = AgentModelExtraKeys.ImageWidth, Modality = AgentModelModality.Image, Type = "int", Label = "Width", Min = 1, Max = 4096 },
                new() { Name = AgentModelExtraKeys.ImageHeight, Modality = AgentModelModality.Image, Type = "int", Label = "Height", Min = 1, Max = 4096 }
            ]
        });
    }
}
