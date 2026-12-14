namespace OmniAgent.Agents.Plugins.Providers;

public class AgentImageGenerationPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "ImageGeneration",
                DisplayName = LS("Plugin.ImageGeneration"),
                Description = LS("Plugin.ImageGenerationDescription"),
                Icon = "image",
                DisplayOrder = 21,
                PluginType = typeof(IAgentImageGenerationPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.ImageGeneration.GenerateImage"),
                        Description = LS("Plugin.ImageGeneration.GenerateImageDescription")
                    }
                ]
            }
        );
    }
}