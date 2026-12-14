namespace OmniAgent.Agents.Plugins.Providers;

public class AgentMicrosoftTeamsPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "MicrosoftTeams",
                DisplayName = LS("Plugin.MicrosoftTeams"),
                Description = LS("Plugin.MicrosoftTeamsDescription"),
                Icon = "apps",
                DisplayOrder = 7,
                PluginType = typeof(IAgentMicrosoftTeamsPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "AppId",
                        DisplayName = LS("AppId"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.MicrosoftTeams.AppIdDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "AppPassword",
                        DisplayName = LS("AppPassword"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.MicrosoftTeams.AppPasswordDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "TenantId",
                        DisplayName = LS("TenantId"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.MicrosoftTeams.TenantIdDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.MicrosoftTeams.SendMessage"),
                        Description = LS("Plugin.MicrosoftTeams.SendMessageDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.MicrosoftTeams.SendImage"),
                        Description = LS("Plugin.MicrosoftTeams.SendImageDescription")
                    }
                ],
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "TeamsMessageReceived",
                        DisplayName = LS("Plugin.Teams.MessageReceived"),
                        Description = LS("Plugin.Teams.MessageReceivedDescription"),
                        EventDataFields =
                        [
                            "EventData.ActivityId",
                            "EventData.ConversationId",
                            "EventData.ChannelId",
                            "EventData.ServiceUrl",
                            "EventData.UserId",
                            "EventData.UserName",
                            "EventData.MessageText",
                            "EventData.MessageDate",
                            "EventData.ChannelData",
                            "EventData.ReplyToId"
                        ]
                    }
                ]
            }
        );
    }
}