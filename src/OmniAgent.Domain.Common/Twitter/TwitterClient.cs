using System;
using System.Net.Http;
using OmniAgent.Twitter.Clients;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Twitter;

public class TwitterClient : ITwitterClient, ITransientDependency
{
    public TwitterRestClient Client { get; }

    public AuthClient Auth => _lazyAuth.Value;
    private readonly Lazy<AuthClient> _lazyAuth;

    public TweetClient Tweet => _lazyTweet.Value;
    private readonly Lazy<TweetClient> _lazyTweet;

    public UserClient User => _lazyUser.Value;
    private readonly Lazy<UserClient> _lazyUser;

    private readonly TwitterCredentials _credentials = new();

    public TwitterClient(IHttpClientFactory httpClientFactory)
    {
        var authenticator = new TwitterAuthenticator(_credentials);
        Client = new TwitterRestClient(httpClientFactory.CreateClient("Twitter"), authenticator);

        _lazyAuth = new Lazy<AuthClient>(() => new AuthClient(this, authenticator));
        _lazyTweet = new Lazy<TweetClient>(() => new TweetClient(this));
        _lazyUser = new Lazy<UserClient>(() => new UserClient(this));
    }

    public void SetCredentials(ITwitterCredentials credentials)
    {
        _credentials.Configure(credentials);
    }

    public void SetConsumerCredentials(string consumerKey, string consumerSecret)
    {
        _credentials.ConsumerKey = consumerKey;
        _credentials.ConsumerSecret = consumerSecret;
    }

    public void SetAccessTokenCredentials(string accessToken, string accessTokenSecret)
    {
        _credentials.AccessToken = accessToken;
        _credentials.AccessTokenSecret = accessTokenSecret;
    }

    public void SetBearerCredentials(string bearerToken)
    {
        _credentials.BearerToken = bearerToken;
    }

    public void ResetCredentials()
    {
        _credentials.Reset();
    }

    public ITwitterCredentials GetCredentials()
    {
        return _credentials;
    }
}