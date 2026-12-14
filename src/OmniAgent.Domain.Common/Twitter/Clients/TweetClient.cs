using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OmniAgent.Twitter.Models;
using OmniAgent.Twitter.Models.Base;
using OmniAgent.Twitter.Models.Parameters;
using RestSharp;

namespace OmniAgent.Twitter.Clients;

public class TweetClient
{
    private TwitterClient TwitterClient { get; }

    public TweetClient(TwitterClient twitterClient)
    {
        TwitterClient = twitterClient;
    }

    public async Task<BaseResponse<List<Tweet>>> FindTweetsByIdAsync(
        TwitterCommaList ids,
        TweetFieldsParameter? tweetFields = null,
        TweetExpansionsParameter? tweetExpansions = null,
        MediaFieldsParameter? mediaFields = null,
        PollFieldsParameter? pollFields = null,
        UserFieldsParameter? userFields = null,
        PlaceFieldsParameter? placeFields = null)
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<Tweet>>>(
            TwitterConstants.Resources.Tweets,
            options: new { ids, tweetFields, tweetExpansions, mediaFields, pollFields, userFields, placeFields }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<Tweet>> FindTweetByIdAsync(
        string id,
        TweetFieldsParameter? tweetFields = null,
        TweetExpansionsParameter? tweetExpansions = null,
        MediaFieldsParameter? mediaFields = null,
        PollFieldsParameter? pollFields = null,
        UserFieldsParameter? userFields = null,
        PlaceFieldsParameter? placeFields = null)
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<Tweet>>(
            TwitterConstants.Resources.TweetsById,
            options: new { tweetFields, tweetExpansions, mediaFields, pollFields, userFields, placeFields },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<TweetCreateResponse>> CreateTweetAsync(TweetCreateRequest request)
    {
        var response = await TwitterClient.Client.PostAsync<BaseResponse<TweetCreateResponse>>(
            TwitterConstants.Resources.Tweets,
            request
        );

        return response.Data!;
    }

    public async Task<BaseResponse<List<Tweet>>> GetUserPostsTimelineAsync(
        string id,
        int maxResults = 1,
        string? sinceId = null,
        string? untilId = null,
        DateTime? startTime = null,
        DateTime? endTime = null,
        string? paginationToken = null,
        TweetFieldsParameter? tweetFields = null,
        TweetExpansionsParameter? tweetExpansions = null,
        MediaFieldsParameter? mediaFields = null,
        PollFieldsParameter? pollFields = null,
        UserFieldsParameter? userFields = null,
        PlaceFieldsParameter? placeFields = null)
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<Tweet>>>(
            TwitterConstants.Resources.UsersByIdTweets,
            options: new
            {
                max_results = maxResults,
                since_id = sinceId,
                until_id = untilId,
                start_time = startTime,
                end_time = endTime,
                pagination_token = paginationToken,
                tweetFields,
                tweetExpansions,
                mediaFields,
                pollFields,
                userFields,
                placeFields
            },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<List<Tweet>>> GetUserMentionsTimelineAsync(
        string id,
        int maxResults = 5,
        string? sinceId = null,
        string? untilId = null,
        DateTime? startTime = null,
        DateTime? endTime = null,
        string? paginationToken = null,
        TweetFieldsParameter? tweetFields = null,
        TweetExpansionsParameter? tweetExpansions = null,
        MediaFieldsParameter? mediaFields = null,
        PollFieldsParameter? pollFields = null,
        UserFieldsParameter? userFields = null,
        PlaceFieldsParameter? placeFields = null)
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<Tweet>>>(
            TwitterConstants.Resources.UsersByIdMentions,
            options: new
            {
                max_results = maxResults,
                since_id = sinceId,
                until_id = untilId,
                start_time = startTime,
                end_time = endTime,
                pagination_token = paginationToken,
                tweetFields,
                tweetExpansions,
                mediaFields,
                pollFields,
                userFields,
                placeFields
            },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<List<Tweet>>> GetUserHomeTimelineAsync(
        string id,
        int maxResults = 10,
        string? sinceId = null,
        string? untilId = null,
        DateTime? startTime = null,
        DateTime? endTime = null,
        string? paginationToken = null,
        TweetFieldsParameter? tweetFields = null,
        TweetExpansionsParameter? tweetExpansions = null,
        MediaFieldsParameter? mediaFields = null,
        PollFieldsParameter? pollFields = null,
        UserFieldsParameter? userFields = null,
        PlaceFieldsParameter? placeFields = null)
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<Tweet>>>(
            TwitterConstants.Resources.UsersByIdTimelinesReverseChronological,
            options: new
            {
                max_results = maxResults,
                since_id = sinceId,
                until_id = untilId,
                start_time = startTime,
                end_time = endTime,
                pagination_token = paginationToken,
                tweetFields,
                tweetExpansions,
                mediaFields,
                pollFields,
                userFields,
                placeFields
            },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<List<Tweet>>> SearchTweetsAsync(
        string query,
        int maxResults = 10,
        string? sinceId = null,
        string? untilId = null,
        DateTime? startTime = null,
        DateTime? endTime = null,
        TweetSortMode? tweetSortMode = null,
        string? nextToken = null,
        string? paginationToken = null,
        TweetFieldsParameter? tweetFields = null,
        TweetExpansionsParameter? tweetExpansions = null,
        MediaFieldsParameter? mediaFields = null,
        PollFieldsParameter? pollFields = null,
        UserFieldsParameter? userFields = null,
        PlaceFieldsParameter? placeFields = null)
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<Tweet>>>(
            TwitterConstants.Resources.TweetsSearchRecent,
            options: new
            {
                query,
                max_results = maxResults,
                since_id = sinceId,
                until_id = untilId,
                start_time = startTime,
                end_time = endTime,
                next_token = nextToken,
                pagination_token = paginationToken,
                sort_order = tweetSortMode,
                tweetFields,
                tweetExpansions,
                mediaFields,
                pollFields,
                userFields,
                placeFields
            }
        );

        return response.Data!;
    }

    public async Task<bool> LikeTweetAsync(string id, string tweetId)
    {
        var response = await TwitterClient.Client.PostAsync<BaseResponse<JObject>>(
            TwitterConstants.Resources.UsersByIdLikes,
            new { tweet_id = tweetId },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!.Data?.Value<bool>("liked") ?? false;
    }

    public async Task<BaseResponse<UsersRetweetsCreateResponse>> RetweetAsync(string id, string tweetId)
    {
        var response = await TwitterClient.Client.PostAsync<BaseResponse<UsersRetweetsCreateResponse>>(
            TwitterConstants.Resources.UsersByIdRetweets,
            new { tweet_id = tweetId },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!;
    }

    public async Task<string> UploadMediaAsync(byte[] media, string mediaType, string? fileName = null)
    {
        var request = new RestRequest(TwitterConstants.Resources.MediaUpload, Method.Post);
        request.AlwaysMultipartFormData = true;
        request.AddFile("media", media, fileName ?? "media", mediaType);

        var response = await TwitterClient.Client.SendAsync<JObject>(request);

        return response.Data?.Value<string>("media_id") ?? string.Empty;
    }

    [return: NotNullIfNotNull("text")]
    public string? TrimTweetLength(string? text, int maxLength = 280)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        if (text.Length <= maxLength)
        {
            return text;
        }

        var lastSentence = text[..maxLength].LastIndexOf('.');
        if (lastSentence > 0)
        {
            return text[..(lastSentence + 1)].Trim();
        }

        return text[..text.LastIndexOf(' ', maxLength - 3)].Trim() + "...";
    }
}