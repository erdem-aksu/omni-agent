namespace OmniAgent.Agents.Providers;

public class AzureOpenAIModelProviderDefinitionProvider : AgentModelProviderDefinitionProviderBase
{
    public override void Define(IAgentModelProviderDefinitionContext context)
    {
        context.Add(new AgentModelProviderDefinition
        {
            Id = AgentModelProviderIds.AzureOpenAI,
            ContextLength = 128000,
            DisplayName = LS("Enum:AgentModelProviderType.AzureOpenAI"),
            Modalities = AgentModelModality.Language | AgentModelModality.Image | AgentModelModality.Audio | AgentModelModality.Embedding,
            Fields =
            [
                new() { Name = AgentModelExtraKeys.ImageWidth, Modality = AgentModelModality.Image, Type = "int", Label = "Width", Min = 1, Max = 4096 },
                new() { Name = AgentModelExtraKeys.ImageHeight, Modality = AgentModelModality.Image, Type = "int", Label = "Height", Min = 1, Max = 4096 },
                new() { Name = AgentModelExtraKeys.AudioVoice, Modality = AgentModelModality.Audio, Type = "string", Label = "Voice", MaxLength = 128 },
                new() { Name = AgentModelExtraKeys.AudioResponseFormat, Modality = AgentModelModality.Audio, Type = "string", Label = "ResponseFormat", MaxLength = 32 },
                new() { Name = AgentModelExtraKeys.AudioSpeed, Modality = AgentModelModality.Audio, Type = "double", Label = "Speed" }
            ]
        });
    }
}
