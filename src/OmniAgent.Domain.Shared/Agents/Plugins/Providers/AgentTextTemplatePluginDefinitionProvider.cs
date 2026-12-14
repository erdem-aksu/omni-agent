namespace OmniAgent.Agents.Plugins.Providers;

public class AgentTextTemplatePluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "TextTemplate",
                DisplayName = LS("Plugin.TextTemplate"),
                Description = LS("Plugin.TextTemplateDescription"),
                Icon = "data_object",
                DisplayOrder = 37,
                PluginType = typeof(IAgentTextTemplatePlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.TextTemplate.RenderTemplate"),
                        Description = LS("Plugin.TextTemplate.RenderTemplateDescription")
                    }
                ]
            }
        );
    }
}