using OmniAgent.Twitter.Clients;

namespace OmniAgent.Twitter;

public interface ITwitterClient
{
    public AuthClient Auth { get; }

    public TweetClient Tweet { get; }

    public UserClient User { get; }

    void SetConsumerCredentials(string consumerKey, string consumerSecret);

    void SetAccessTokenCredentials(string accessToken, string accessTokenSecret);

    void SetBearerCredentials(string bearerToken);

    void ResetCredentials();

    ITwitterCredentials GetCredentials();
}