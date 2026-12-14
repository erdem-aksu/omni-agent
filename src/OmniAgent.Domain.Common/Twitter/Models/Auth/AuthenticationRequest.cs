namespace OmniAgent.Twitter.Models.Auth;

public class AuthenticationRequest
{
    public string? Id { get; set; }

    public string ConsumerKey { get; set; } = null!;

    public string ConsumerSecret { get; set; } = null!;

    public string AuthorizationKey { get; set; } = null!;

    public string AuthorizationSecret { get; set; } = null!;

    public string VerifierCode { get; set; } = null!;

    public string AuthorizationURL { get; set; } = null!;
}