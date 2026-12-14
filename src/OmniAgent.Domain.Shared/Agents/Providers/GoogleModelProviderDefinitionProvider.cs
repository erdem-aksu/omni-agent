namespace OmniAgent.Agents.Providers;

public class GoogleModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.Google,
            ContextLength = 1000000,
            DisplayName = LS("Enum:AgentModelProviderType.Google"),
            Modalities = AgentModelModality.Language | AgentModelModality.Image | AgentModelModality.Video,
            Fields =
            [
                new() { Name = AgentModelExtraKeys.ImageAspectRatio, Modality = AgentModelModality.Image, Type = "select", Label = "AspectRatio", Options = ["16:9", "9:16", "1:1", "4:3", "3:4", "21:9", "9:21", "5:4", "4:5", "3:2", "2:3"] },
                new() { Name = AgentModelExtraKeys.ImageNegativePrompt, Modality = AgentModelModality.Image, Type = "string", Label = "NegativePrompt", MaxLength = 2000 },
                new() { Name = AgentModelExtraKeys.VideoAspectRatio, Modality = AgentModelModality.Video, Type = "select", Label = "AspectRatio", Options = ["16:9", "9:16", "1:1", "4:3", "3:4"] },
                new() { Name = AgentModelExtraKeys.VideoResolution, Modality = AgentModelModality.Video, Type = "string", Label = "Resolution" },
                new() { Name = AgentModelExtraKeys.VideoDuration, Modality = AgentModelModality.Video, Type = "int", Label = "Duration" },
                new() { Name = AgentModelExtraKeys.VideoNegativePrompt, Modality = AgentModelModality.Video, Type = "string", Label = "NegativePrompt", MaxLength = 2000 },
                new() { Name = AgentModelExtraKeys.UseAgentImageGeneration, Modality = AgentModelModality.Video, Type = "bool", Label = "UseAgentImageGeneration" },
                new() { Name = AgentModelExtraKeys.UseAgentAudioGeneration, Modality = AgentModelModality.Video, Type = "bool", Label = "UseAgentAudioGeneration" }
            ]
        });
    }
}
