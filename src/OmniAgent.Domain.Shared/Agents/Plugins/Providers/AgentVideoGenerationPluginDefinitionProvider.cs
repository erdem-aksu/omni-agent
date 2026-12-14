namespace OmniAgent.Agents.Plugins.Providers;

public class AgentVideoGenerationPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "VideoGeneration",
                DisplayName = LS("Plugin.VideoGeneration"),
                Description = LS("Plugin.VideoGenerationDescription"),
                Icon = "video_library",
                DisplayOrder = 22,
                PluginType = typeof(IAgentVideoGenerationPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.VideoGeneration.GenerateVideo"),
                        Description = LS("Plugin.VideoGeneration.GenerateVideoDescription")
                    }
                ]
            }
        );
    }
}