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
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "ChatMessageReceived",
                        IsAutomationTrigger = false,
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