using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using SpotifyAPI.Web;
using Volo.Abp;
using Volo.Abp.Caching;

namespace OmniAgent.Agents.Plugins;

public class AgentSpotifyPlugin : BaseAgentPlugin, IAgentSpotifyPlugin
{
    public string ClientId => Configuration.GetValueOrDefaultAs<string>("ClientId") ?? string.Empty;

    public string ClientSecret => Configuration.GetValueOrDefaultAs<string>("ClientSecret") ?? string.Empty;

    public string RefreshToken => Configuration.GetValueOrDefaultAs<string>("RefreshToken") ?? string.Empty;

    public string AccessToken => Configuration.GetValueOrDefaultAs<string>("AccessToken") ?? string.Empty;

    public string WatchKey => Configuration.GetValueOrDefaultAs<string>("WatchKey") ?? string.Empty;

    private Lazy<SpotifyClient>? _spotifyClientLazy;
    private SpotifyClient SpotifyClient => _spotifyClientLazy!.Value;

    public override async Task InitializeAsync(AgentKernelPluginContext context)
    {
        await base.InitializeAsync(context);

        _spotifyClientLazy = new Lazy<SpotifyClient>(() => new SpotifyClient(AccessToken));
    }

    public async Task<(string RequestToken, string AuthorizationUrl)> GetAuthorizationUrlAsync()
    {
        var cache = LazyServiceProvider.LazyGetRequiredService<IDistributedCache<string>>();
        var configuration = LazyServiceProvider.LazyGetRequiredService<IConfiguration>();

        var csrfState = Guid.NewGuid().ToString();

        var loginRequest = new LoginRequest(
            new Uri($"{configuration["App:SelfUrl"]!.TrimEnd('/')}/api/integration/spotify/auth"),
            ClientId,
            LoginRequest.ResponseType.Code
        )
        {
            State = csrfState,
            Scope =
            [
                Scopes.UserReadCurrentlyPlaying,
                Scopes.PlaylistReadPrivate,
                Scopes.PlaylistReadCollaborative,
                Scopes.PlaylistModifyPublic,
                Scopes.PlaylistModifyPrivate
            ]
        };

        await cache.SetAsync(
            $"SpotifyOAuth:{csrfState}",
            ClientId,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            }
        );

        return (csrfState, loginRequest.ToUri().ToString());
    }

    public async Task<(string AccessToken, string RefreshToken, int ExpiresIn)> GetAccessTokenAsync(string requestToken)
    {
        Check.NotNullOrWhiteSpace(requestToken, nameof(requestToken));

        var cache = LazyServiceProvider.LazyGetRequiredService<IDistributedCache<string>>();
        var configuration = LazyServiceProvider.LazyGetRequiredService<IConfiguration>();

        try
        {
            var code = await cache.GetAsync($"SpotifyOAuth:{requestToken}:{ClientId}")
                       ?? throw new Exception();

            await cache.RemoveAsync($"SpotifyOAuth:{requestToken}:{ClientId}");

            var response = await new OAuthClient().RequestToken(
                new AuthorizationCodeTokenRequest(ClientId, ClientSecret, code, new Uri($"{configuration["App:SelfUrl"]!.TrimEnd('/')}/api/integration/spotify/auth"))
            );

            return (response.AccessToken, response.RefreshToken, response.ExpiresIn);
        }
        catch
        {
            throw new UserFriendlyException(L["FailedToRequestSpotifyAccessToken"]);
        }
    }

    public async Task<string> GetCurrentPlayingTrackAsync()
    {
        var playback = await GetCurrentPlaybackStateAsync();
        if (playback?.Item == null)
        {
            return "No track currently playing";
        }

        if (playback.Item is FullTrack track)
        {
            var artists = string.Join(", ", track.Artists.Select(a => a.Name));
            return $"{track.Name} by {artists}";
        }

        return "Unknown track";
    }

    public async Task PauseTrackAsync()
    {
        await SpotifyClient.Player.PausePlayback();
    }

    public async Task ResumeTrackAsync()
    {
        await SpotifyClient.Player.ResumePlayback();
    }

    public async Task SkipToNextTrackAsync()
    {
        await SpotifyClient.Player.SkipNext();
    }

    public async Task SkipToPreviousTrackAsync()
    {
        await SpotifyClient.Player.SkipPrevious();
    }

    private async Task<CurrentlyPlaying?> GetCurrentPlaybackStateAsync()
    {
        try
        {
            return await SpotifyClient.Player.GetCurrentlyPlaying(new PlayerCurrentlyPlayingRequest());
        }
        catch
        {
            return null;
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GetCurrentPlayingTrackAsync, "GetCurrentPlayingTrack", "Gets the currently playing track information"),
            Kernel.CreateFunctionFromMethod(PauseTrackAsync, "PauseTrack", "Pauses the currently playing track"),
            Kernel.CreateFunctionFromMethod(ResumeTrackAsync, "ResumeTrack", "Resumes the currently paused track"),
            Kernel.CreateFunctionFromMethod(SkipToNextTrackAsync, "SkipToNextTrack", "Skips to the next track"),
            Kernel.CreateFunctionFromMethod(SkipToPreviousTrackAsync, "SkipToPreviousTrack", "Skips to the previous track")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}