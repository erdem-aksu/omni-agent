namespace OmniAgent.Agents.Plugins.Providers;

public class AgentLogPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Log",
                DisplayName = LS("Plugin.Log"),
                Description = LS("Plugin.LogDescription"),
                Icon = "feedback",
                DisplayOrder = 36,
                PluginType = typeof(IAgentLogPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Log.LogMessage"),
                        Description = LS("Plugin.Log.LogMessageDescription")
                    }
                ]
            }
        );
    }
}