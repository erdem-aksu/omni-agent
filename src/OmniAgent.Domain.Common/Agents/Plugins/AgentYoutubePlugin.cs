using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Upload;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using Volo.Abp;
using Volo.Abp.Caching;
using BaseClientService = Google.Apis.Services.BaseClientService;

namespace OmniAgent.Agents.Plugins;

public class AgentYoutubePlugin : BaseAgentPlugin, IAgentYoutubePlugin
{
    public string ClientId => Configuration.GetValueOrDefaultAs<string>("ClientId") ?? string.Empty;

    public string ClientSecret => Configuration.GetValueOrDefaultAs<string>("ClientSecret") ?? string.Empty;

    public string RefreshToken => Configuration.GetValueOrDefaultAs<string>("RefreshToken") ?? string.Empty;

    public string AccessToken => Configuration.GetValueOrDefaultAs<string>("AccessToken") ?? string.Empty;

    public async Task<(string RequestToken, string AuthorizationUrl)> GetAuthorizationUrlAsync()
    {
        var cache = LazyServiceProvider.LazyGetRequiredService<IDistributedCache<string>>();
        var configuration = LazyServiceProvider.LazyGetRequiredService<IConfiguration>();

        var csrfState = Guid.NewGuid().ToString();

        var codeFlow = new GoogleAuthorizationCodeFlow(
            new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = new ClientSecrets
                {
                    ClientId = ClientId
                },
                Scopes =
                [
                    "https://www.googleapis.com/auth/youtube.readonly",
                    "https://www.googleapis.com/auth/youtube.upload"
                ],
                UserDefinedQueryParams = new Dictionary<string, string>
                {
                    { "state", csrfState },
                    { "prompt", "consent select_account" }
                }
            }
        );

        var uri = codeFlow.CreateAuthorizationCodeRequest($"{configuration["App:SelfUrl"]!.TrimEnd('/')}/api/integration/youtube/auth").Build();

        await cache.SetAsync(
            $"YoutubeOAuth:{csrfState}",
            ClientId,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            }
        );

        return (csrfState, uri.ToString());
    }

    public async Task<(string AccessToken, string RefreshToken, int ExpiresIn)> GetAccessTokenAsync(string requestToken)
    {
        Check.NotNullOrWhiteSpace(requestToken, nameof(requestToken));

        var cache = LazyServiceProvider.LazyGetRequiredService<IDistributedCache<string>>();
        var configuration = LazyServiceProvider.LazyGetRequiredService<IConfiguration>();

        try
        {
            var code = await cache.GetAsync($"YoutubeOAuth:{requestToken}:{ClientId}")
                       ?? throw new Exception();

            await cache.RemoveAsync($"YoutubeOAuth:{requestToken}:{ClientId}");

            var flow = new GoogleAuthorizationCodeFlow(
                new GoogleAuthorizationCodeFlow.Initializer
                {
                    ClientSecrets = new ClientSecrets
                    {
                        ClientId = ClientId,
                        ClientSecret = ClientSecret
                    },
                    Scopes =
                    [
                        YouTubeService.Scope.YoutubeReadonly,
                        YouTubeService.Scope.YoutubeUpload
                    ]
                }
            );

            var tokenResponse = await flow.ExchangeCodeForTokenAsync(
                "user",
                code,
                $"{configuration["App:SelfUrl"]!.TrimEnd('/')}/api/integration/youtube/auth",
                CancellationToken.None
            );

            return (tokenResponse.AccessToken, tokenResponse.RefreshToken, (int?) tokenResponse.ExpiresInSeconds ?? 3600);
        }
        catch
        {
            throw new UserFriendlyException(L["FailedToRequestYoutubeAccessToken"]);
        }
    }

    public async Task<(string AccessToken, string RefreshToken, int ExpiresIn)> RefreshAccessTokenAsync()
    {
        Check.NotNullOrWhiteSpace(RefreshToken, nameof(RefreshToken));

        try
        {
            var codeFlow = new GoogleAuthorizationCodeFlow(
                new GoogleAuthorizationCodeFlow.Initializer
                {
                    ClientSecrets = new ClientSecrets
                    {
                        ClientId = ClientId,
                        ClientSecret = ClientSecret
                    },
                    Scopes =
                    [
                        "https://www.googleapis.com/auth/youtube.readonly",
                        "https://www.googleapis.com/auth/youtube.upload"
                    ]
                }
            );

            var tokenResponse = await codeFlow.RefreshTokenAsync(
                "user",
                RefreshToken,
                CancellationToken.None
            );

            return (tokenResponse.AccessToken, tokenResponse.RefreshToken, (int?) tokenResponse.ExpiresInSeconds ?? 3600);
        }
        catch
        {
            throw new UserFriendlyException(L["FailedToRequestYoutubeAccessToken"]);
        }
    }

    public async Task<string> UploadVideoAsync(
        byte[] videoData,
        string title,
        string description,
        [Description("The privacy status of the video: 'public', 'private', or 'unlisted'.")]
        string privacyStatus = "public")
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var video = new Video
            {
                Snippet = new VideoSnippet
                {
                    Title = title,
                    Description = description,
                    CategoryId = "22" // People & Blogs category
                },
                Status = new VideoStatus
                {
                    PrivacyStatus = privacyStatus,
                    SelfDeclaredMadeForKids = false
                }
            };

            using var videoStream = new MemoryStream(videoData);

            var videosInsertRequest = youtubeService.Videos.Insert(
                video,
                "snippet,status",
                videoStream,
                "video/*"
            );

            videosInsertRequest.NotifySubscribers = true;

            var progress = await videosInsertRequest.UploadAsync();

            if (progress.Status != UploadStatus.Completed)
            {
                throw new Exception("Video upload failed");
            }

            return videosInsertRequest.ResponseBody.Id;
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to upload video to YouTube: {ex.Message}", ex);
        }
    }

    public async Task CommentOnVideoAsync(string videoId, string commentText)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var commentThread = new CommentThread
            {
                Snippet = new CommentThreadSnippet
                {
                    VideoId = videoId,
                    TopLevelComment = new Comment
                    {
                        Snippet = new CommentSnippet
                        {
                            TextOriginal = commentText
                        }
                    }
                }
            };

            var commentThreadInsertRequest = youtubeService.CommentThreads.Insert(commentThread, "snippet");
            await commentThreadInsertRequest.ExecuteAsync();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to comment on YouTube video: {ex.Message}", ex);
        }
    }

    public async Task LikeVideoAsync(string videoId)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var ratingRequest = youtubeService.Videos.Rate(videoId, VideosResource.RateRequest.RatingEnum.Like);
            await ratingRequest.ExecuteAsync();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to like YouTube video: {ex.Message}", ex);
        }
    }

    public async Task DislikeVideoAsync(string videoId)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var ratingRequest = youtubeService.Videos.Rate(videoId, VideosResource.RateRequest.RatingEnum.Dislike);
            await ratingRequest.ExecuteAsync();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to dislike YouTube video: {ex.Message}", ex);
        }
    }

    public async Task SubscribeToChannelAsync(string channelId)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var subscription = new Subscription
            {
                Snippet = new SubscriptionSnippet
                {
                    ResourceId = new ResourceId
                    {
                        Kind = "youtube#channel",
                        ChannelId = channelId
                    }
                }
            };

            var subscriptionInsertRequest = youtubeService.Subscriptions.Insert(subscription, "snippet");
            await subscriptionInsertRequest.ExecuteAsync();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to subscribe to YouTube channel: {ex.Message}", ex);
        }
    }

    public async Task UnsubscribeFromChannelAsync(string channelId)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            // First, find the subscription ID
            var subscriptionsListRequest = youtubeService.Subscriptions.List("id");
            subscriptionsListRequest.Mine = true;
            subscriptionsListRequest.ForChannelId = channelId;

            var subscriptionsResponse = await subscriptionsListRequest.ExecuteAsync();

            if (subscriptionsResponse.Items.Count > 0)
            {
                var subscriptionId = subscriptionsResponse.Items[0].Id;
                var subscriptionDeleteRequest = youtubeService.Subscriptions.Delete(subscriptionId);
                await subscriptionDeleteRequest.ExecuteAsync();
            }
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to unsubscribe from YouTube channel: {ex.Message}", ex);
        }
    }

    public async Task<string[]> SearchVideosAsync(string query, int maxResults = 10)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var searchListRequest = youtubeService.Search.List("snippet");
            searchListRequest.Q = query;
            searchListRequest.MaxResults = maxResults;
            searchListRequest.Type = "video";

            var searchResponse = await searchListRequest.ExecuteAsync();

            return searchResponse.Items.Select(item => item.Id.VideoId).ToArray();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to search YouTube videos: {ex.Message}", ex);
        }
    }

    public async Task<object> GetVideoDetailsAsync(string videoId)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var videosListRequest = youtubeService.Videos.List("snippet,statistics,status");
            videosListRequest.Id = videoId;

            var videosResponse = await videosListRequest.ExecuteAsync();

            if (videosResponse.Items.Count == 0)
            {
                throw new Exception($"Video with ID {videoId} not found");
            }

            return videosResponse.Items[0];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to get YouTube video details: {ex.Message}", ex);
        }
    }

    public async Task<object> GetChannelDetailsAsync(string channelId)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var channelsListRequest = youtubeService.Channels.List("snippet,statistics");
            channelsListRequest.Id = channelId;

            var channelsResponse = await channelsListRequest.ExecuteAsync();

            if (channelsResponse.Items.Count == 0)
            {
                throw new Exception($"Channel with ID {channelId} not found");
            }

            return channelsResponse.Items[0];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to get YouTube channel details: {ex.Message}", ex);
        }
    }

    public async Task<object> GetMyChannelAsync()
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var channelsListRequest = youtubeService.Channels.List("snippet,statistics");
            channelsListRequest.Mine = true;

            var channelsResponse = await channelsListRequest.ExecuteAsync();

            if (channelsResponse.Items.Count == 0)
            {
                throw new Exception("No channel found for authenticated user");
            }

            return channelsResponse.Items[0];
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to get YouTube channel details: {ex.Message}", ex);
        }
    }

    public async Task<object[]> GetChannelVideosAsync(string channelId, int maxResults = 10)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var searchListRequest = youtubeService.Search.List("snippet");
            searchListRequest.ChannelId = channelId;
            searchListRequest.MaxResults = maxResults;
            searchListRequest.Type = "video";
            searchListRequest.Order = SearchResource.ListRequest.OrderEnum.Date;

            var searchResponse = await searchListRequest.ExecuteAsync();

            var videoIds = searchResponse.Items.Select(item => item.Id.VideoId).ToArray();

            if (videoIds.Length == 0)
            {
                return [];
            }

            var videosListRequest = youtubeService.Videos.List("snippet,statistics,status");
            videosListRequest.Id = string.Join(",", videoIds);

            var videosResponse = await videosListRequest.ExecuteAsync();

            return videosResponse.Items.ToArray<object>();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to get YouTube channel videos: {ex.Message}", ex);
        }
    }

    public async Task<object[]> GetVideoCommentsAsync(string videoId, int maxResults = 10)
    {
        try
        {
            using var youtubeService = CreateYouTubeService();

            var commentThreadsListRequest = youtubeService.CommentThreads.List("snippet,replies");
            commentThreadsListRequest.VideoId = videoId;
            commentThreadsListRequest.MaxResults = maxResults;
            commentThreadsListRequest.Order = CommentThreadsResource.ListRequest.OrderEnum.Relevance;

            var commentThreadsResponse = await commentThreadsListRequest.ExecuteAsync();

            return commentThreadsResponse.Items.ToArray<object>();
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to get YouTube video comments: {ex.Message}", ex);
        }
    }

    private YouTubeService CreateYouTubeService()
    {
        return new YouTubeService(
            new BaseClientService.Initializer
            {
                HttpClientInitializer = new UserCredential(
                    new GoogleAuthorizationCodeFlow(
                        new GoogleAuthorizationCodeFlow.Initializer
                        {
                            ClientSecrets = new ClientSecrets
                            {
                                ClientId = ClientId,
                                ClientSecret = ClientSecret
                            }
                        }
                    ),
                    "user",
                    new TokenResponse
                    {
                        AccessToken = AccessToken,
                        RefreshToken = RefreshToken,
                        IssuedUtc = DateTime.UtcNow,
                        ExpiresInSeconds = 3600
                    }
                ),
                ApplicationName = "OmniAgent"
            }
        );
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(UploadVideoAsync, "UploadVideo", "Uploads a video to YouTube"),
            Kernel.CreateFunctionFromMethod(CommentOnVideoAsync, "CommentOnVideo", "Comments on a YouTube video"),
            Kernel.CreateFunctionFromMethod(LikeVideoAsync, "LikeVideo", "Likes a YouTube video"),
            Kernel.CreateFunctionFromMethod(DislikeVideoAsync, "DislikeVideo", "Dislikes a YouTube video"),
            Kernel.CreateFunctionFromMethod(SubscribeToChannelAsync, "SubscribeToChannel", "Subscribes to a YouTube channel"),
            Kernel.CreateFunctionFromMethod(UnsubscribeFromChannelAsync, "UnsubscribeFromChannel", "Unsubscribes from a YouTube channel"),
            Kernel.CreateFunctionFromMethod(SearchVideosAsync, "SearchVideos", "Searches for YouTube videos"),
            Kernel.CreateFunctionFromMethod(GetVideoDetailsAsync, "GetVideoDetails", "Gets details of a YouTube video"),
            Kernel.CreateFunctionFromMethod(GetChannelDetailsAsync, "GetChannelDetails", "Gets details of a YouTube channel"),
            Kernel.CreateFunctionFromMethod(GetMyChannelAsync, "GetMyChannel", "Gets the authenticated user's YouTube channel"),
            Kernel.CreateFunctionFromMethod(GetChannelVideosAsync, "GetChannelVideos", "Gets videos from a YouTube channel"),
            Kernel.CreateFunctionFromMethod(GetVideoCommentsAsync, "GetVideoComments", "Gets comments on a YouTube video")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}