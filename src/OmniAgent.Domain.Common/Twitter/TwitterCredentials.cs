namespace OmniAgent.Twitter;

public class TwitterCredentials : ITwitterCredentials
{
    public string? ConsumerKey { get; set; }

    public string? ConsumerSecret { get; set; }

    public string? BearerToken { get; set; }

    public string? AccessToken { get; set; }

    public string? AccessTokenSecret { get; set; }

    public TwitterCredentials()
    {
    }

    public TwitterCredentials(string? consumerKey, string? consumerSecret)
    {
        ConsumerKey = consumerKey;
        ConsumerSecret = consumerSecret;
    }

    public TwitterCredentials(string? consumerKey, string? consumerSecret, string? accessToken, string? accessTokenSecret)
    {
        ConsumerKey = consumerKey;
        ConsumerSecret = consumerSecret;
        AccessToken = accessToken;
        AccessTokenSecret = accessTokenSecret;
    }

    public TwitterCredentials(string? consumerKey, string? consumerSecret, string? bearerToken)
    {
        ConsumerKey = consumerKey;
        ConsumerSecret = consumerSecret;
        BearerToken = bearerToken;
    }

    public void Configure(ITwitterCredentials? source)
    {
        if (source == null)
        {
            return;
        }

        ConsumerKey = source.ConsumerKey;
        ConsumerSecret = source.ConsumerSecret;
        BearerToken = source.BearerToken;
        AccessToken = source.AccessToken;
        AccessTokenSecret = source.AccessTokenSecret;
        BearerToken = source.BearerToken;
    }

    public void Reset()
    {
        ConsumerKey = null;
        ConsumerSecret = null;
        BearerToken = null;
        AccessToken = null;
        AccessTokenSecret = null;
    }
}