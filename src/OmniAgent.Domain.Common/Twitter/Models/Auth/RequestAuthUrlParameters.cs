using Newtonsoft.Json;

namespace OmniAgent.Twitter.Models.Auth;

public class RequestAuthUrlParameters
{
    [JsonProperty("oauth_callback")]
    public string CallbackUrl { get; set; } = "oob";

    [JsonProperty("force_login")]
    public bool? ForceLogin { get; set; }

    [JsonProperty("screen_name")]
    public string? ScreenName { get; set; }

    [JsonProperty("x_auth_access_type")]
    public AuthAccessType? AuthAccessType { get; set; }
}