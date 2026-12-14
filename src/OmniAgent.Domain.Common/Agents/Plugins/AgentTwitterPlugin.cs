using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.SemanticKernel;
using OmniAgent.Twitter;
using OmniAgent.Twitter.Models;
using OmniAgent.Twitter.Models.Auth;

namespace OmniAgent.Agents.Plugins;

public class AgentTwitterPlugin : BaseAgentPlugin, IAgentTwitterPlugin
{
    public string ConsumerKey => Configuration.GetValueOrDefaultAs<string>("ConsumerKey") ?? string.Empty;

    public string ConsumerSecret => Configuration.GetValueOrDefaultAs<string>("ConsumerSecret") ?? string.Empty;

    public string AccessToken => Configuration.GetValueOrDefaultAs<string>("AccessToken") ?? string.Empty;

    public string AccessTokenSecret => Configuration.GetValueOrDefaultAs<string>("AccessTokenSecret") ?? string.Empty;

    private ITwitterClient TwitterClient => LazyServiceProvider.LazyGetRequiredService<ITwitterClient>();
    private IMemoryCache Cache => LazyServiceProvider.LazyGetRequiredService<IMemoryCache>();

    public async Task<(string RequestToken, string AuthorizationUrl)> GetAuthorizationUrlAsync()
    {
        try
        {
            if (string.IsNullOrEmpty(ConsumerKey) || string.IsNullOrEmpty(ConsumerSecret))
            {
                throw new Exception("Twitter Consumer Key and Consumer Secret must be configured");
            }

            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);

            var result = await TwitterClient.Auth.RequestAuthUrlAsync(
                new RequestAuthUrlParameters
                {
                    CallbackUrl = TwitterConstants.OAuthPinCodeParam
                }
            );

            return (result.AuthorizationKey, result.AuthorizationURL);
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to get Twitter authorization URL: {ex.Message}", ex);
        }
    }

    public async Task<(string AccessToken, string AccessTokenSecret)> ExchangeVerifierForAccessTokenAsync(string requestToken, string verifier)
    {
        try
        {
            if (string.IsNullOrEmpty(ConsumerKey) || string.IsNullOrEmpty(ConsumerSecret))
            {
                throw new Exception("Twitter Consumer Key and Consumer Secret must be configured");
            }

            if (string.IsNullOrEmpty(requestToken))
            {
                throw new Exception("Request token is required");
            }

            if (string.IsNullOrEmpty(verifier))
            {
                throw new Exception("Verifier (PIN) is required");
            }

            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);

            var result = await TwitterClient.Auth.RequestAccessTokenAsync(
                new AuthenticationRequest
                {
                    AuthorizationKey = requestToken,
                    VerifierCode = verifier
                }
            );

            if (string.IsNullOrEmpty(result.AccessToken) || string.IsNullOrEmpty(result.AccessTokenSecret))
            {
                throw new Exception("Failed to obtain access token and secret from Twitter");
            }

            return (result.AccessToken, result.AccessTokenSecret);
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to exchange verifier for access token: {ex.Message}", ex);
        }
    }

    public async Task<string> PostTweetAsync(
        string text,
        [Description("Optional media ID to attach to the tweet.")]
        string? mediaId = null)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var tweetRequest = new TweetCreateRequest
            {
                Text = text
            };

            if (mediaId != null)
            {
                tweetRequest.Media = new TweetCreateRequest.TweetMedia
                {
                    MediaIds = [mediaId]
                };
            }

            var tweetResponse = (await TwitterClient.Tweet.CreateTweetAsync(tweetRequest)).Data
                                ?? throw new Exception("Failed to create tweet");

            return tweetResponse.Id;
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to post tweet: {ex.Message}", ex);
        }
    }

    public async Task LikeTweetAsync(string userId, string tweetId)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            await TwitterClient.Tweet.LikeTweetAsync(userId, tweetId);
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to like tweet: {ex.Message}", ex);
        }
    }

    public async Task RetweetAsync(string userId, string tweetId)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            await TwitterClient.Tweet.RetweetAsync(userId, tweetId);
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to retweet: {ex.Message}", ex);
        }
    }

    public async Task<string> ReplyToTweetAsync(
        string text,
        [Description("The ID of the tweet to reply to.")]
        string inReplyToTweetId)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var tweetRequest = new TweetCreateRequest
            {
                Text = text,
                Reply = new TweetCreateRequest.TweetReply
                {
                    InReplyToTweetId = inReplyToTweetId
                }
            };

            var tweetResponse = (await TwitterClient.Tweet.CreateTweetAsync(tweetRequest)).Data
                                ?? throw new Exception("Failed to create reply tweet");

            return tweetResponse.Id;
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to reply to tweet: {ex.Message}", ex);
        }
    }

    public async Task<string> QuoteTweetAsync(
        string text,
        [Description("The ID of the tweet to quote.")]
        string quoteTweetId)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var tweetRequest = new TweetCreateRequest
            {
                Text = text,
                QuoteTweetId = quoteTweetId
            };

            var tweetResponse = (await TwitterClient.Tweet.CreateTweetAsync(tweetRequest)).Data
                                ?? throw new Exception("Failed to create quote tweet");

            return tweetResponse.Id;
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to quote tweet: {ex.Message}", ex);
        }
    }

    public async Task<string> UploadMediaAsync(
        byte[] mediaData,
        [Description("The type of media, e.g., 'image/jpeg', 'video/mp4'.")]
        string mediaType)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            return await TwitterClient.Tweet.UploadMediaAsync(mediaData, mediaType);
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to upload media: {ex.Message}", ex);
        }
    }

    public async Task<string[]> FetchMentionsAsync(int count = 20)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var user = await GetCachedUserAsync();

            var mentions = await TwitterClient.Tweet.GetUserMentionsTimelineAsync(user.Id, count);
            return mentions.Data?.Select(tweet => tweet.Text).ToArray() ?? [];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to fetch mentions: {ex.Message}", ex);
        }
    }

    public async Task<string[]> FetchHomeTimelineAsync(int count = 20)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var user = await GetCachedUserAsync();

            var timeline = await TwitterClient.Tweet.GetUserHomeTimelineAsync(user.Id, count);
            return timeline.Data?.Select(tweet => tweet.Text).ToArray() ?? [];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to fetch home timeline: {ex.Message}", ex);
        }
    }

    public async Task<string[]> FetchUserPostsAsync(string userId, int count = 10)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var posts = await TwitterClient.Tweet.GetUserPostsTimelineAsync(userId, count);
            return posts.Data?.Select(tweet => tweet.Text).ToArray() ?? [];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to fetch user posts: {ex.Message}", ex);
        }
    }

    public async Task<string[]> SearchTweetsAsync(string query, int count = 10)
    {
        try
        {
            TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
            TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);

            var searchResults = await TwitterClient.Tweet.SearchTweetsAsync(query, count);
            return searchResults.Data?.Select(tweet => tweet.Text).ToArray() ?? [];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to search tweets: {ex.Message}", ex);
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(PostTweetAsync, "PostTweet", "Posts a tweet to Twitter"),
            Kernel.CreateFunctionFromMethod(LikeTweetAsync, "LikeTweet", "Likes a tweet"),
            Kernel.CreateFunctionFromMethod(RetweetAsync, "Retweet", "Retweets a tweet"),
            Kernel.CreateFunctionFromMethod(ReplyToTweetAsync, "ReplyToTweet", "Replies to a tweet"),
            Kernel.CreateFunctionFromMethod(QuoteTweetAsync, "QuoteTweet", "Quotes a tweet"),
            Kernel.CreateFunctionFromMethod(UploadMediaAsync, "UploadMedia", "Uploads media to Twitter"),
            Kernel.CreateFunctionFromMethod(FetchMentionsAsync, "FetchMentions", "Fetches recent mentions for the authenticated user"),
            Kernel.CreateFunctionFromMethod(FetchHomeTimelineAsync, "FetchHomeTimeline", "Fetches recent tweets from the user's home timeline"),
            Kernel.CreateFunctionFromMethod(FetchUserPostsAsync, "FetchUserPosts", "Fetches recent posts from a specific user"),
            Kernel.CreateFunctionFromMethod(SearchTweetsAsync, "SearchTweets", "Searches for tweets matching a query")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    private async Task<User> GetCachedUserAsync()
    {
        return await Cache.GetOrCreateAsync(
            $"Twitter:User_{AccessToken}",
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);
                TwitterClient.SetConsumerCredentials(ConsumerKey, ConsumerSecret);
                TwitterClient.SetAccessTokenCredentials(AccessToken, AccessTokenSecret);
                var user = await TwitterClient.User.FindMyUser();
                return user.Data;
            }
        ) ?? throw new Exception("Failed to get Twitter user");
    }
}