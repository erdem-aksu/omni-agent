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
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.SendMessage"),
                        Description = LS("Plugin.Slack.SendMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.UploadFile"),
                        Description = LS("Plugin.Slack.UploadFileDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.DeleteMessage"),
                        Description = LS("Plugin.Slack.DeleteMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.GetChannelInfo"),
                        Description = LS("Plugin.Slack.GetChannelInfoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.GetUserInfo"),
                        Description = LS("Plugin.Slack.GetUserInfoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.GetChannelMessages"),
                        Description = LS("Plugin.Slack.GetChannelMessagesDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.InviteUserToChannel"),
                        Description = LS("Plugin.Slack.InviteUserToChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.CreateChannel"),
                        Description = LS("Plugin.Slack.CreateChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.JoinChannel"),
                        Description = LS("Plugin.Slack.JoinChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Slack.LeaveChannel"),
                        Description = LS("Plugin.Slack.LeaveChannelDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "SlackMessageReceived",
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