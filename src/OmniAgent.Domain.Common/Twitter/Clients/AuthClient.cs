using System.Threading.Tasks;
using OmniAgent.Extensions;
using OmniAgent.Twitter.Exceptions;
using OmniAgent.Twitter.Models.Auth;
using RestSharp.Authenticators.OAuth;

namespace OmniAgent.Twitter.Clients;

public class AuthClient
{
    private TwitterClient TwitterClient { get; }
    private TwitterAuthenticator Authenticator { get; }

    public AuthClient(TwitterClient twitterClient, TwitterAuthenticator authenticator)
    {
        TwitterClient = twitterClient;
        Authenticator = authenticator;
    }

    public async Task<AuthenticationRequest> RequestAuthUrlAsync(RequestAuthUrlParameters request)
    {
        Authenticator.SetOAuthType(OAuthType.RequestToken);

        var response = await TwitterClient.Client.PostAsync<object>(
            TwitterConstants.Resources.AuthRequestToken,
            options: request
        );

        Authenticator.SetOAuthType(OAuthType.AccessToken);

        var match = TwitterConstants.AuthRequestTokenParserRegex.Match(response.Content!);

        if (!match.Success)
        {
            throw new TwitterClientException("Failed to parse request token from response.");
        }

        var model = new AuthenticationRequest
        {
            AuthorizationKey = match.Groups["oauth_token"].Value,
            AuthorizationSecret = match.Groups["oauth_token_secret"].Value,
            AuthorizationURL = $"{TwitterConstants.BaseUrl}{TwitterConstants.Resources.AuthAuthorize}"
                .AddQueryParam("oauth_token", match.Groups["oauth_token"].Value)
                .AddQueryParam("force_login", request.ForceLogin)
                .AddQueryParam("screen_name", request.ScreenName)
        };

        return model;
    }

    public async Task<ITwitterCredentials> RequestAccessTokenAsync(AuthenticationRequest request)
    {
        Authenticator.SetOAuthType(OAuthType.RequestToken);
        Authenticator.Token = request.AuthorizationKey;
        Authenticator.TokenSecret = request.AuthorizationSecret;
        Authenticator.Verifier = request.VerifierCode;

        var response = await TwitterClient.Client.PostAsync<object>(
            TwitterConstants.Resources.AuthAccessToken
        );

        Authenticator.SetOAuthType(OAuthType.AccessToken);

        var match = TwitterConstants.AuthAccessTokenParserRegex.Match(response.Content!);

        if (!match.Success)
        {
            throw new TwitterClientException("Failed to parse access token from response.");
        }

        var model = new TwitterCredentials(
            Authenticator.Credentials.ConsumerKey,
            Authenticator.Credentials.ConsumerSecret,
            match.Groups["oauth_token"].Value,
            match.Groups["oauth_token_secret"].Value
        );

        return model;
    }
}