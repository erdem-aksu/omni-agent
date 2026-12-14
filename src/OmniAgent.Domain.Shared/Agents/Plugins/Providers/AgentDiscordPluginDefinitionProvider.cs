using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentDiscordPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Discord",
                DisplayName = LS("Plugin.Discord"),
                Description = LS("Plugin.DiscordDescription"),
                Icon = "apps",
                DisplayOrder = 3,
                PluginType = typeof(IAgentDiscordPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "BotToken",
                        DisplayName = LS("BotToken"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Discord.BotTokenDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowPrivateMessages",
                        DisplayName = LS("Plugin.Discord.AllowPrivateMessages"),
                        ValueType = typeof(bool),
                        DefaultValue = false,
                        Description = LS("Plugin.Discord.AllowPrivateMessagesDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedGuilds",
                        DisplayName = LS("Plugin.Discord.AllowedGuilds"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Discord.AllowedGuildsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedChannels",
                        DisplayName = LS("Plugin.Discord.AllowedChannels"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Discord.AllowedChannelsDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.SendMessage"),
                        Description = LS("Plugin.Discord.SendMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.BanUser"),
                        Description = LS("Plugin.Discord.BanUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.KickUser"),
                        Description = LS("Plugin.Discord.KickUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.MuteUser"),
                        Description = LS("Plugin.Discord.MuteUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.DeleteMessage"),
                        Description = LS("Plugin.Discord.DeleteMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.WarnUser"),
                        Description = LS("Plugin.Discord.WarnUserDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.GetChannelMessages"),
                        Description = LS("Plugin.Discord.GetChannelMessagesDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.GetUserInfo"),
                        Description = LS("Plugin.Discord.GetUserInfoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.CreateChannel"),
                        Description = LS("Plugin.Discord.CreateChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.AddRole"),
                        Description = LS("Plugin.Discord.AddRoleDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Discord.RemoveRole"),
                        Description = LS("Plugin.Discord.RemoveRoleDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "DiscordMessageReceived",
                        DisplayName = LS("Plugin.Discord.MessageReceived"),
                        Description = LS("Plugin.Discord.MessageReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.BotId",
                            "EventData.BotUsername",
                            "EventData.BotDiscriminator",
                            "EventData.BotIsBot",
                            "EventData.BotCreatedAt",
                            "EventData.MessageId",
                            "EventData.ChannelId",
                            "EventData.ChannelName",
                            "EventData.ChannelType",
                            "EventData.GuildId",
                            "EventData.GuildName",
                            "EventData.ChannelTopic",
                            "EventData.GuildIconUrl",
                            "EventData.GuildOwnerId",
                            "EventData.UserId",
                            "EventData.Username",
                            "EventData.UserGlobalName",
                            "EventData.UserDiscriminator",
                            "EventData.UserIsBot",
                            "EventData.UserIsAdmin",
                            "EventData.UserAvatarUrl",
                            "EventData.UserRoles",
                            "EventData.Content",
                            "EventData.MessageType",
                            "EventData.Timestamp",
                            "EventData.EditedTimestamp",
                            "EventData.RepliedToMessageId",
                            "EventData.RepliedToUserId",
                            "EventData.RepliedToUsername",
                            "EventData.RepliedToGlobalName",
                            "EventData.RepliedToMessageType",
                            "EventData.RepliedToMessageText",
                            "EventData.RepliedToUserIsBot",
                            "EventData.MentionedUsers",
                            "EventData.MentionedRoles",
                            "EventData.MentionedChannels",
                            "EventData.Attachments",
                            "EventData.EmbedTitles",
                            "EventData.EmbedDescriptions",
                            "EventData.StickerNames",
                            "EventData.MessageReactionCounts"
                        ]
                    }
                ]
            }
        );
    }
}