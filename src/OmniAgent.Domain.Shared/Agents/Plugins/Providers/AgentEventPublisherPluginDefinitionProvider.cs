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
                PluginType = typeof(IAgentEventPublisherPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.EventPublisher.PublishEvent"),
                        Description = LS("Plugin.EventPublisher.PublishEventDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.EventPublisher.PublishEventWithResponse"),
                        Description = LS("Plugin.EventPublisher.PublishEventWithResponseDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.EventPublisher.PublishAgentEvent"),
                        Description = LS("Plugin.EventPublisher.PublishAgentEventDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.EventPublisher.PublishAgentEventWithResponse"),
                        Description = LS("Plugin.EventPublisher.PublishAgentEventWithResponseDescription")
                    }
                ]
            }
        );
    }
}