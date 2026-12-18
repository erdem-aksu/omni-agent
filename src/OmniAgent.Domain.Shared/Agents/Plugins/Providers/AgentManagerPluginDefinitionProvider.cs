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
                PluginType = typeof(IAgentOmniManagerPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.OmniManager.ListAgents"),
                        Description = LS("Plugin.OmniManager.ListAgentsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.OmniManager.GetAgentStatus"),
                        Description = LS("Plugin.OmniManager.GetAgentStatusDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.OmniManager.ListAutomations"),
                        Description = LS("Plugin.OmniManager.ListAutomationsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.OmniManager.GetRecentAgentLogs"),
                        Description = LS("Plugin.OmniManager.GetRecentAgentLogsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.OmniManager.ListModelProviders"),
                        Description = LS("Plugin.OmniManager.ListModelProvidersDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.OmniManager.ProposeAction"),
                        Description = LS("Plugin.OmniManager.ProposeActionDescription")
                    }
                ]
            }
        );
    }
}