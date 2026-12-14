namespace OmniAgent.Agents.Plugins.Providers;

public class AgentWebChatPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "WebChat",
                DisplayName = LS("Plugin.WebChat"),
                Description = LS("Plugin.WebChatDescription"),
                Icon = "chat",
                DisplayOrder = 9,
                PluginType = typeof(IAgentWebChatPlugin),
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebChat.SendMessage"),
                        Description = LS("Plugin.WebChat.SendMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebChat.SendTypingIndicator"),
                        Description = LS("Plugin.WebChat.SendTypingIndicatorDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebChat.SendImageResponse"),
                        Description = LS("Plugin.WebChat.SendImageResponseDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebChat.SendImageGenerationStatus"),
                        Description = LS("Plugin.WebChat.SendImageGenerationStatusDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebChat.SendStreamChunk"),
                        Description = LS("Plugin.WebChat.SendStreamChunkDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebChat.SendStreamEnd"),
                        Description = LS("Plugin.WebChat.SendStreamEndDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "ChatMessageReceived",
                        DisplayName = LS("Plugin.WebChat.MessageReceived"),
                        Description = LS("Plugin.WebChat.MessageReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.SessionId",
                            "EventData.MessageText",
                            "EventData.AttachmentData",
                            "EventData.AttachmentName",
                            "EventData.AttachmentContentType"
                        ]
                    }
                ]
            }
        );
    }
}