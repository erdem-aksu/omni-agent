namespace OmniAgent.Agents.Plugins.Providers;

public class AgentHttpPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Http",
                DisplayName = LS("Plugin.Http"),
                Description = LS("Plugin.HttpDescription"),
                Icon = "http",
                DisplayOrder = 34,
                PluginType = typeof(IAgentHttpPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Http.Get"),
                        Description = LS("Plugin.Http.GetDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Http.Post"),
                        Description = LS("Plugin.Http.PostDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Http.Put"),
                        Description = LS("Plugin.Http.PutDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Http.Delete"),
                        Description = LS("Plugin.Http.DeleteDescription")
                    }
                ]
            }
        );
    }
}