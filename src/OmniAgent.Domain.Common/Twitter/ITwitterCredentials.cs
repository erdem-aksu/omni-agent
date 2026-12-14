namespace OmniAgent.Twitter;

public interface ITwitterCredentials
{
    public string? ConsumerKey { get; }

    public string? ConsumerSecret { get; }

    public string? BearerToken { get; }

    public string? AccessToken { get; }

    public string? AccessTokenSecret { get; }
}