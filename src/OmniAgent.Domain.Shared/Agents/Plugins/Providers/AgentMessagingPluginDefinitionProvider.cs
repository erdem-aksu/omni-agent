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
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "AgentTaskReceived",
                        DisplayName = LS("Plugin.AgentMessaging.TaskReceived"),
                        Description = LS("Plugin.AgentMessaging.TaskReceivedDescription"),
                        CreateBuiltInTemplate = agentId => AutomationTemplate.SingleAiStep(
                            "agent-task",
                            "Agent task",
                            "Carry out the task in the event data field TaskText; extra input is in ContextJson. Reply with the result only, in plain text. The agent that sent the task receives your reply as the result.",
                            agentId
                        ),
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
                        CreateBuiltInTemplate = agentId => AutomationTemplate.SingleAiStep(
                            "agent-message",
                            "Agent message",
                            "Read the message in the event data field TaskText, sent by the agent named in FromAgentName. If it asks for something, answer briefly in plain text.",
                            agentId
                        ),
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