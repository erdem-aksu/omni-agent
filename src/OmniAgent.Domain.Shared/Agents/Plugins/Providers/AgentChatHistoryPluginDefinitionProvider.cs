namespace OmniAgent.Agents.Plugins.Providers;

public class AgentChatHistoryPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "ChatHistory",
                DisplayName = LS("Plugin.ChatHistory"),
                Description = LS("Plugin.ChatHistoryDescription"),
                Icon = "message",
                DisplayOrder = 30,
                PluginType = typeof(IAgentChatHistoryPlugin)
            }
        );
    }
}