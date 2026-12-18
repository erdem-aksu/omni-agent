namespace OmniAgent.Agents.Plugins.Providers;

public class AgentManagerPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "OmniManager",
                DisplayName = LS("Plugin.OmniManager"),
                Description = LS("Plugin.OmniManagerDescription"),
                Icon = "admin_panel_settings",
                DisplayOrder = 37,
                ReachesOtherAgents = true,
                PluginType = typeof(IAgentOmniManagerPlugin)
            }
        );
    }
}