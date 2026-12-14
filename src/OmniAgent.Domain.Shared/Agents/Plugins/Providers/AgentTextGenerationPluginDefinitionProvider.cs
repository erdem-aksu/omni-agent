namespace OmniAgent.Agents.Plugins.Providers;

public class AgentTextGenerationPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "TextGeneration",
                DisplayName = LS("Plugin.TextGeneration"),
                Description = LS("Plugin.TextGenerationDescription"),
                Icon = "text_fields",
                DisplayOrder = 20,
                PluginType = typeof(IAgentTextGenerationPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.TextGeneration.GenerateText"),
                        Description = LS("Plugin.TextGeneration.GenerateTextDescription")
                    }
                ]
            }
        );
    }
}