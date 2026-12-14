using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentTwitterPlugin : IAgentPlugin
{
    string ConsumerKey { get; }

    string ConsumerSecret { get; }

    string AccessToken { get; }

    string AccessTokenSecret { get; }

    Task<(string RequestToken, string AuthorizationUrl)> GetAuthorizationUrlAsync();

    Task<(string AccessToken, string AccessTokenSecret)> ExchangeVerifierForAccessTokenAsync(string requestToken, string verifier);

    Task<string> PostTweetAsync(string text, string? mediaId = null);

    Task LikeTweetAsync(string userId, string tweetId);

    Task RetweetAsync(string userId, string tweetId);

    Task<string> ReplyToTweetAsync(string text, string inReplyToTweetId);

    Task<string> QuoteTweetAsync(string text, string quoteTweetId);

    Task<string> UploadMediaAsync(byte[] mediaData, string mediaType);

    Task<string[]> FetchMentionsAsync(int count = 20);

    Task<string[]> FetchHomeTimelineAsync(int count = 20);

    Task<string[]> FetchUserPostsAsync(string userId, int count = 10);

    Task<string[]> SearchTweetsAsync(string query, int count = 10);
}