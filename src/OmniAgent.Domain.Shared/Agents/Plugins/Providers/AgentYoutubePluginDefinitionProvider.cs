using System;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentYoutubePluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Youtube",
                DisplayName = LS("Plugin.Youtube"),
                Description = LS("Plugin.YoutubeDescription"),
                Icon = "apps",
                DisplayOrder = 4,
                PluginType = typeof(IAgentYoutubePlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "ClientId",
                        DisplayName = LS("ClientId"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Youtube.ClientIdDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "ClientSecret",
                        DisplayName = LS("ClientSecret"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Youtube.ClientSecretDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "RefreshToken",
                        DisplayName = LS("RefreshToken"),
                        ValueType = typeof(string),
                        IsRequired = false,
                        IsEncrypted = true,
                        IsHiddenToClients = true
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "AccessToken",
                        DisplayName = LS("AccessToken"),
                        ValueType = typeof(string),
                        IsRequired = false,
                        IsEncrypted = true,
                        IsHiddenToClients = true
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "ExpiresAt",
                        DisplayName = LS("ExpiresAt"),
                        ValueType = typeof(DateTime?),
                        IsRequired = false,
                        IsEncrypted = false,
                        IsHiddenToClients = true
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AuthRequestToken",
                        DisplayName = LS("AuthRequestToken"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        IsHiddenToClients = true
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.UploadVideo"),
                        Description = LS("Plugin.Youtube.UploadVideoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.CommentOnVideo"),
                        Description = LS("Plugin.Youtube.CommentOnVideoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.LikeVideo"),
                        Description = LS("Plugin.Youtube.LikeVideoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.DislikeVideo"),
                        Description = LS("Plugin.Youtube.DislikeVideoDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.SubscribeToChannel"),
                        Description = LS("Plugin.Youtube.SubscribeToChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.UnsubscribeFromChannel"),
                        Description = LS("Plugin.Youtube.UnsubscribeFromChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.SearchVideos"),
                        Description = LS("Plugin.Youtube.SearchVideosDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.GetVideoDetails"),
                        Description = LS("Plugin.Youtube.GetVideoDetailsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.GetChannelDetails"),
                        Description = LS("Plugin.Youtube.GetChannelDetailsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.GetMyChannel"),
                        Description = LS("Plugin.Youtube.GetMyChannelDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.GetChannelVideos"),
                        Description = LS("Plugin.Youtube.GetChannelVideosDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Youtube.GetVideoComments"),
                        Description = LS("Plugin.Youtube.GetVideoCommentsDescription")
                    }
                ],
                UiActionDefinitions =
                [
                    new AgentPluginUiActionDefinition
                    {
                        Type = PluginUiActionType.Redirect,
                        Name = "Authorize",
                        DisplayName = LS("Authorize"),
                        UrlFactory = async plugin =>
                        {
                            if (plugin is not IAgentYoutubePlugin youtubePlugin)
                            {
                                throw new ArgumentException($"Plugin is not an instance of {nameof(IAgentYoutubePlugin)}", nameof(plugin));
                            }

                            try
                            {
                                var (requestToken, authorizationUrl) = await youtubePlugin.GetAuthorizationUrlAsync();
                                plugin.Configuration["AuthRequestToken"] = requestToken;
                                return authorizationUrl;
                            }
                            catch
                            {
                                return null;
                            }
                        }
                    },
                    new AgentPluginUiActionDefinition
                    {
                        Type = PluginUiActionType.OnSave,
                        ActionFactory = async plugin =>
                        {
                            if (plugin is not IAgentYoutubePlugin youtubePlugin)
                            {
                                throw new ArgumentException($"Plugin is not an instance of {nameof(IAgentYoutubePlugin)}", nameof(plugin));
                            }

                            var requestToken = plugin.Configuration.GetValueOrDefaultAs<string>("AuthRequestToken");

                            if (string.IsNullOrEmpty(requestToken))
                            {
                                return null;
                            }

                            try
                            {
                                var (accessToken, refreshToken, expiresIn) = await youtubePlugin.GetAccessTokenAsync(requestToken);

                                plugin.Configuration["AuthRequestToken"] = null;
                                plugin.Configuration["AccessToken"] = accessToken;
                                plugin.Configuration["RefreshToken"] = refreshToken;
                                plugin.Configuration["ExpiresAt"] = DateTime.UtcNow.AddSeconds(expiresIn).AddMinutes(-5);
                            }
                            catch
                            {
                                throw new UserFriendlyException(L["FailedToRequestYoutubeAccessToken"]);
                            }

                            return null;
                        }
                    }
                ]
            }
        );
    }
}