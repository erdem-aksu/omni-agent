namespace OmniAgent.Agents.Plugins.Providers;

public class AgentEventPublisherPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "EventPublisher",
                DisplayName = LS("Plugin.EventPublisher"),
                Description = LS("Plugin.EventPublisherDescription"),
                Icon = "event",
                DisplayOrder = 35,
                ReachesOtherAgents = true,
                PluginType = typeof(IAgentEventPublisherPlugin)
            }
        );
    }
}