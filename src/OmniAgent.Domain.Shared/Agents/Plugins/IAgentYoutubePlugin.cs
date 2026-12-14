using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentYoutubePlugin : IAgentPlugin
{
    string ClientId { get; }

    string ClientSecret { get; }

    string RefreshToken { get; }

    string AccessToken { get; }

    Task<(string RequestToken, string AuthorizationUrl)> GetAuthorizationUrlAsync();

    Task<(string AccessToken, string RefreshToken, int ExpiresIn)> GetAccessTokenAsync(string requestToken);

    Task<(string AccessToken, string RefreshToken, int ExpiresIn)> RefreshAccessTokenAsync();

    Task<string> UploadVideoAsync(byte[] videoData, string title, string description, string privacyStatus = "public");

    Task CommentOnVideoAsync(string videoId, string commentText);

    Task LikeVideoAsync(string videoId);

    Task DislikeVideoAsync(string videoId);

    Task SubscribeToChannelAsync(string channelId);

    Task UnsubscribeFromChannelAsync(string channelId);

    Task<string[]> SearchVideosAsync(string query, int maxResults = 10);

    Task<object> GetVideoDetailsAsync(string videoId);

    Task<object> GetChannelDetailsAsync(string channelId);

    Task<object> GetMyChannelAsync();

    Task<object[]> GetChannelVideosAsync(string channelId, int maxResults = 10);

    Task<object[]> GetVideoCommentsAsync(string videoId, int maxResults = 10);
}