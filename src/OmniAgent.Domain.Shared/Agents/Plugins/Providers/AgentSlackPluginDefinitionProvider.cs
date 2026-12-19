namespace OmniAgent.Agents.Plugins.Providers;

public class AgentSlackPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Slack",
                DisplayName = LS("Plugin.Slack"),
                Description = LS("Plugin.SlackDescription"),
                Icon = "apps",
                DisplayOrder = 6,
                PluginType = typeof(IAgentSlackPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "AppToken",
                        DisplayName = LS("AppToken"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Slack.AppTokenDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "BotToken",
                        DisplayName = LS("BotToken"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Slack.BotTokenDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "SlackMessageReceived",
                        IsExternalChannel = true,
                        DisplayName = LS("Plugin.Slack.MessageReceived"),
                        Description = LS("Plugin.Slack.MessageReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.ChannelId",
                            "EventData.ChannelType",
                            "EventData.UserId",
                            "EventData.MessageText",
                            "EventData.MessageTimestamp",
                            "EventData.ThreadTimestamp",
                            "EventData.MessageType"
                        ]
                    }
                ]
            }
        );
    }
}