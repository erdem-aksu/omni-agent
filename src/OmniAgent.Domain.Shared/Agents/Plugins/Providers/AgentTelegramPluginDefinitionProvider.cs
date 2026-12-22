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
                ApprovalChannelFields = ["BotToken"],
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
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedUsers",
                        DisplayName = LS("Plugin.Telegram.AllowedUsers"),
                        ValueType = typeof(List<string>),
                        IsRequired = false,
                        IsEncrypted = false,
                        Description = LS("Plugin.Telegram.AllowedUsersDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "TelegramMessageReceived",
                        IsExternalChannel = true,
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