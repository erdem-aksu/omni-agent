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
                Icon = "menu_book",
                DisplayOrder = 31,
                PluginType = typeof(IAgentKnowledgeBasePlugin)
            }
        );
    }
}