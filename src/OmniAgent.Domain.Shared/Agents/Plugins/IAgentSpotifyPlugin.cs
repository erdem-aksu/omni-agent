using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentSpotifyPlugin : IAgentPlugin
{
    string ClientId { get; }

    string ClientSecret { get; }

    string RefreshToken { get; }

    string AccessToken { get; }

    string WatchKey { get; }

    Task<(string RequestToken, string AuthorizationUrl)> GetAuthorizationUrlAsync();

    Task<(string AccessToken, string RefreshToken, int ExpiresIn)> GetAccessTokenAsync(string requestToken);

    Task<string> GetCurrentPlayingTrackAsync();

    Task PauseTrackAsync();

    Task ResumeTrackAsync();

    Task SkipToNextTrackAsync();

    Task SkipToPreviousTrackAsync();
}