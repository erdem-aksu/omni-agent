namespace OmniAgent.Agents.Plugins.Providers;

public class AgentKnowledgeBasePluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "KnowledgeBase",
                DisplayName = LS("Plugin.KnowledgeBase"),
                Description = LS("Plugin.KnowledgeBaseDescription"),
                Icon = "database",
                DisplayOrder = 31,
                PluginType = typeof(IAgentKnowledgeBasePlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.KnowledgeBase.SearchKnowledgeBase"),
                        Description = LS("Plugin.KnowledgeBase.SearchKnowledgeBaseDescription")
                    }
                ]
            }
        );
    }
}