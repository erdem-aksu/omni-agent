namespace OmniAgent.Agents.Plugins.Providers;

public class AgentMessagingPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "AgentMessaging",
                DisplayName = LS("Plugin.AgentMessaging"),
                Description = LS("Plugin.AgentMessagingDescription"),
                Icon = "forum",
                DisplayOrder = 36,
                ReachesOtherAgents = true,
                PluginType = typeof(IAgentMessagingPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.AgentMessaging.ListAgents"),
                        Description = LS("Plugin.AgentMessaging.ListAgentsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.AgentMessaging.DelegateTask"),
                        Description = LS("Plugin.AgentMessaging.DelegateTaskDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.AgentMessaging.AskAgent"),
                        Description = LS("Plugin.AgentMessaging.AskAgentDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.AgentMessaging.SendMessageToAgent"),
                        Description = LS("Plugin.AgentMessaging.SendMessageToAgentDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "AgentTaskReceived",
                        DisplayName = LS("Plugin.AgentMessaging.TaskReceived"),
                        Description = LS("Plugin.AgentMessaging.TaskReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.TaskId",
                            "EventData.CorrelationId",
                            "EventData.FromAgentId",
                            "EventData.FromAgentName",
                            "EventData.TaskText",
                            "EventData.ContextJson",
                            "EventData.ChatSessionId",
                            "EventData.ParentTaskId",
                            "EventData.Depth"
                        ]
                    },
                    new AgentPluginEventDefinition
                    {
                        Name = "AgentMessageReceived",
                        DisplayName = LS("Plugin.AgentMessaging.MessageReceived"),
                        Description = LS("Plugin.AgentMessaging.MessageReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.TaskId",
                            "EventData.CorrelationId",
                            "EventData.FromAgentId",
                            "EventData.FromAgentName",
                            "EventData.TaskText",
                            "EventData.ContextJson",
                            "EventData.ChatSessionId",
                            "EventData.ParentTaskId",
                            "EventData.Depth"
                        ]
                    }
                ]
            }
        );
    }
}