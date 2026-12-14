using System;
using System.Security.Cryptography;
using System.Text;
using OmniAgent.Helpers;

namespace OmniAgent.Agents;

public static class AgentClientTokens
{
    public static string Issue(Agent agent)
    {
        var token = Base64Url.Encode(RandomNumberGenerator.GetBytes(32));
        agent.ClientTokenHash = Hash(token);

        return token;
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim()))).ToLowerInvariant();
}