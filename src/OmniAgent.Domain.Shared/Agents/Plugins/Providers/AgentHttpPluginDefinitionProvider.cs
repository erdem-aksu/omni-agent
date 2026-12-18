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
                PluginType = typeof(IAgentHttpPlugin)
            }
        );
    }
}