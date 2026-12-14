using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentTelegramPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Telegram",
                DisplayName = LS("Plugin.Telegram"),
                Description = LS("Plugin.TelegramDescription"),
                Icon = "apps",
                DisplayOrder = 2,
                PluginType = typeof(IAgentTelegramPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "BotToken",
                        DisplayName = LS("BotToken"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Telegram.BotTokenDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowPrivateMessages",
                        DisplayName = LS("AllowPrivateMessages"),
                        ValueType = typeof(bool),
                        IsRequired = false,
                        IsEncrypted = false,
                        Description = LS("Plugin.Telegram.AllowPrivateMessagesDescription"),
                        DefaultValue = false
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedGroups",
                        DisplayName = LS("AllowedGroups"),
                        ValueType = typeof(List<string>),
                        IsRequired = false,
                        IsEncrypted = false,
                        Description = LS("Plugin.Telegram.AllowedGroupsDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.SendMessage"),
                        Description = LS("Plugin.Telegram.SendMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.SendMedia"),
                        Description = LS("Plugin.Telegram.SendMediaDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.SendMediaStream"),
                        Description = LS("Plugin.Telegram.SendMediaStreamDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.SendChatAction"),
                        Description = LS("Plugin.Telegram.SendChatActionDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.BanUser"),
                        Description = LS("Plugin.Telegram.BanUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.KickUser"),
                        Description = LS("Plugin.Telegram.KickUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.MuteUser"),
                        Description = LS("Plugin.Telegram.MuteUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.DeleteMessage"),
                        Description = LS("Plugin.Telegram.DeleteMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.WarnUser"),
                        Description = LS("Plugin.Telegram.WarnUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.GetChatInfo"),
                        Description = LS("Plugin.Telegram.GetChatInfoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.GetUserInfo"),
                        Description = LS("Plugin.Telegram.GetUserInfoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.GetChatMembers"),
                        Description = LS("Plugin.Telegram.GetChatMembersDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.PinMessage"),
                        Description = LS("Plugin.Telegram.PinMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.UnpinMessage"),
                        Description = LS("Plugin.Telegram.UnpinMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Telegram.LeaveChat"),
                        Description = LS("Plugin.Telegram.LeaveChatDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "TelegramMessageReceived",
                        DisplayName = LS("Plugin.Telegram.MessageReceived"),
                        Description = LS("Plugin.Telegram.MessageReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.BotId",
                            "EventData.BotUsername",
                            "EventData.ChatId",
                            "EventData.ChatType",
                            "EventData.UserId",
                            "EventData.Username",
                            "EventData.FirstName",
                            "EventData.LastName",
                            "EventData.IsBot",
                            "EventData.MessageId",
                            "EventData.MessageType",
                            "EventData.MessageText",
                            "EventData.MessageDate",
                            "EventData.RepliedToMessageId",
                            "EventData.RepliedToUserId",
                            "EventData.RepliedToUsername",
                            "EventData.RepliedToFirstName",
                            "EventData.RepliedToLastName",
                            "EventData.RepliedToMessageType",
                            "EventData.RepliedToMessageText",
                            "EventData.RepliedToUserIsBot",
                            "EventData.CustomEmojis",
                            "EventData.MentionedUsernames",
                            "EventData.Commands",
                            "EventData.FileId"
                        ]
                    }
                ]
            }
        );
    }
}