using System;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentTwitterPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Twitter",
                DisplayName = LS("Plugin.Twitter"),
                Description = LS("Plugin.TwitterDescription"),
                Icon = "apps",
                DisplayOrder = 1,
                PluginType = typeof(IAgentTwitterPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "ConsumerKey",
                        DisplayName = LS("ConsumerKey"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Twitter.ConsumerKeyDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "ConsumerSecret",
                        DisplayName = LS("ConsumerSecret"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Twitter.ConsumerSecretDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "PinCode",
                        DisplayName = LS("PinCode"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.Twitter.PinCodeDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AuthRequestToken",
                        DisplayName = LS("AuthRequestToken"),
                        ValueType = typeof(string),
                        IsRequired = true,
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
                        IsHiddenToClients = true,
                        Description = LS("Plugin.Twitter.AccessTokenDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AccessTokenSecret",
                        DisplayName = LS("AccessTokenSecret"),
                        ValueType = typeof(string),
                        IsRequired = false,
                        IsEncrypted = true,
                        IsHiddenToClients = true,
                        Description = LS("Plugin.Twitter.AccessTokenSecretDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.PostTweet"),
                        Description = LS("Plugin.Twitter.PostTweetDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.LikeTweet"),
                        Description = LS("Plugin.Twitter.LikeTweetDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.Retweet"),
                        Description = LS("Plugin.Twitter.RetweetDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.ReplyToTweet"),
                        Description = LS("Plugin.Twitter.ReplyToTweetDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.QuoteTweet"),
                        Description = LS("Plugin.Twitter.QuoteTweetDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.UploadMedia"),
                        Description = LS("Plugin.Twitter.UploadMediaDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.FetchMentions"),
                        Description = LS("Plugin.Twitter.FetchMentionsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.FetchHomeTimeline"),
                        Description = LS("Plugin.Twitter.FetchHomeTimelineDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.FetchUserPosts"),
                        Description = LS("Plugin.Twitter.FetchUserPostsDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Twitter.SearchTweets"),
                        Description = LS("Plugin.Twitter.SearchTweetsDescription")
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
                            if (plugin is not IAgentTwitterPlugin twitterPlugin)
                            {
                                throw new ArgumentException($"Plugin is not an instance of {nameof(IAgentTwitterPlugin)}", nameof(plugin));
                            }

                            try
                            {
                                var (requestToken, authorizationUrl) = await twitterPlugin.GetAuthorizationUrlAsync();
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
                            if (plugin is not IAgentTwitterPlugin twitterPlugin)
                            {
                                throw new ArgumentException($"Plugin is not an instance of {nameof(IAgentTwitterPlugin)}", nameof(plugin));
                            }

                            var pinCode = plugin.Configuration.GetValueOrDefaultAs<string>("PinCode");
                            var requestToken = plugin.Configuration.GetValueOrDefaultAs<string>("AuthRequestToken");

                            if (string.IsNullOrEmpty(pinCode) || string.IsNullOrEmpty(requestToken))
                            {
                                return null;
                            }

                            try
                            {
                                var (accessToken, accessTokenSecret) = await twitterPlugin.ExchangeVerifierForAccessTokenAsync(requestToken, pinCode);

                                plugin.Configuration["PinCode"] = null;
                                plugin.Configuration["AuthRequestToken"] = null;
                                plugin.Configuration["AccessToken"] = accessToken;
                                plugin.Configuration["AccessTokenSecret"] = accessTokenSecret;
                            }
                            catch
                            {
                                throw new UserFriendlyException(L["FailedToRequestTwitterAccessToken"]);
                            }

                            return null;
                        }
                    }
                ]
            }
        );
    }
}