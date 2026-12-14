using System.Threading;
using System.Threading.Tasks;
using RestSharp;
using RestSharp.Authenticators;
using RestSharp.Authenticators.OAuth;

namespace OmniAgent.Twitter;

public class TwitterAuthenticator : OAuth1Authenticator, IAuthenticator
{
    public ITwitterCredentials Credentials { get; }

    public override string? Version { get; set; } = "1.0";

    public override OAuthSignatureMethod SignatureMethod { get; set; } = OAuthSignatureMethod.HmacSha1;

    public override OAuthType Type { get; set; } = OAuthType.AccessToken;

    public TwitterAuthenticator(ITwitterCredentials credentials)
    {
        Credentials = credentials;
    }

    public new ValueTask Authenticate(IRestClient client, RestRequest request, CancellationToken cancellationToken = default)
    {
        ConsumerKey = Credentials.ConsumerKey;
        ConsumerSecret = Credentials.ConsumerSecret;

        if (Type == OAuthType.AccessToken)
        {
            Token = Credentials.AccessToken;
            TokenSecret = Credentials.AccessTokenSecret;
        }

        return base.Authenticate(client, request, cancellationToken);
    }

    public void SetOAuthType(OAuthType type)
    {
        Type = type;
    }
}