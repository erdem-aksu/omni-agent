using Microsoft.Extensions.Configuration;

namespace OmniAgent.Account;

public class SsoOptions
{
    public const string SectionName = "Authentication:Sso";
    public const string Scheme = "sso";

    public string? Authority { get; set; }

    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public string DisplayName { get; set; } = "SSO";

    public bool AutoProvision { get; set; }

    public bool TrustEmail { get; set; }

    public bool IsEnabled => !string.IsNullOrWhiteSpace(Authority) && !string.IsNullOrWhiteSpace(ClientId);

    public static SsoOptions From(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<SsoOptions>() ?? new SsoOptions();
}