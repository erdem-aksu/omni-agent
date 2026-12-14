namespace OmniAgent.Agents.Plugins.Providers;

public class AgentAudioGenerationPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "AudioGeneration",
                DisplayName = LS("Plugin.AudioGeneration"),
                Description = LS("Plugin.AudioGenerationDescription"),
                Icon = "volume_up",
                DisplayOrder = 23,
                PluginType = typeof(IAgentAudioGenerationPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.AudioGeneration.GenerateAudio"),
                        Description = LS("Plugin.AudioGeneration.GenerateAudioDescription")
                    }
                ]
            }
        );
    }
}