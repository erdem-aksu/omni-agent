using System.Security.Cryptography;
using System.Text;
using OmniAgent.Helpers;

namespace OmniAgent.Security;

public static class OAuthPkce
{
    public const string ChallengeMethod = "S256";

    public static string CreateVerifier() => Base64Url.Encode(RandomNumberGenerator.GetBytes(32));

    public static string CreateChallenge(string verifier) =>
        Base64Url.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
}