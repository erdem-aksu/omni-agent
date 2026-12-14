using System;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentSpotifyPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Spotify",
                DisplayName = LS("Plugin.Spotify"),
                Description = LS("Plugin.SpotifyDescription"),
                Icon = "apps",
                DisplayOrder = 8,
                PluginType = typeof(IAgentSpotifyPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "ClientId",
                        DisplayName = LS("ClientId"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Spotify.ClientIdDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "ClientSecret",
                        DisplayName = LS("ClientSecret"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Spotify.ClientSecretDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "RefreshToken",
                        DisplayName = LS("RefreshToken"),
                        ValueType = typeof(string),
                        IsRequired = false,
                        IsEncrypted = true,
                        Description = LS("Plugin.Spotify.RefreshTokenDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "AccessToken",
                        DisplayName = LS("AccessToken"),
                        ValueType = typeof(string),
                        IsRequired = false,
                        IsEncrypted = true,
                        Description = LS("Plugin.Spotify.AccessTokenDescription")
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
                        DisplayName = LS("Plugin.Spotify.GetCurrentPlayingTrack"),
                        Description = LS("Plugin.Spotify.GetCurrentPlayingTrackDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Spotify.PauseTrack"),
                        Description = LS("Plugin.Spotify.PauseTrackDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Spotify.ResumeTrack"),
                        Description = LS("Plugin.Spotify.ResumeTrackDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Spotify.SkipToNextTrack"),
                        Description = LS("Plugin.Spotify.SkipToNextTrackDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Spotify.SkipToPreviousTrack"),
                        Description = LS("Plugin.Spotify.SkipToPreviousTrackDescription")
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
                            if (plugin is not IAgentSpotifyPlugin spotifyPlugin)
                            {
                                throw new ArgumentException($"Plugin is not an instance of {nameof(IAgentSpotifyPlugin)}", nameof(plugin));
                            }

                            try
                            {
                                var (requestToken, authorizationUrl) = await spotifyPlugin.GetAuthorizationUrlAsync();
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
                            if (plugin is not IAgentSpotifyPlugin spotifyPlugin)
                            {
                                throw new ArgumentException($"Plugin is not an instance of {nameof(IAgentSpotifyPlugin)}", nameof(plugin));
                            }

                            var requestToken = plugin.Configuration.GetValueOrDefaultAs<string>("AuthRequestToken");

                            if (string.IsNullOrEmpty(requestToken))
                            {
                                return null;
                            }

                            try
                            {
                                var (accessToken, refreshToken, expiresIn) = await spotifyPlugin.GetAccessTokenAsync(requestToken);

                                plugin.Configuration["AuthRequestToken"] = null;
                                plugin.Configuration["AccessToken"] = accessToken;
                                plugin.Configuration["RefreshToken"] = refreshToken;
                                plugin.Configuration["ExpiresAt"] = DateTime.UtcNow.AddSeconds(expiresIn).AddMinutes(-5);
                            }
                            catch
                            {
                                throw new UserFriendlyException(L["FailedToRequestSpotifyAccessToken"]);
                            }

                            return null;
                        }
                    }
                ]
            }
        );
    }
}