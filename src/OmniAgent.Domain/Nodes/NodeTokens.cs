using System;
using System.Security.Cryptography;
using System.Text;
using OmniAgent.Helpers;

namespace OmniAgent.Nodes;

public static class NodeTokens
{
    public static string Generate() => Base64Url.Encode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim()))).ToLowerInvariant();

    // Containers get this instead of the node token, so a leaked one never exposes the secret shared by the whole node.
    public static string DeriveAgentToken(string nodeToken, Guid agentId) =>
        $"{agentId:N}.{Base64Url.Encode(HMACSHA256.HashData(Encoding.UTF8.GetBytes(nodeToken.Trim()), agentId.ToByteArray()))}";

    public static bool TryGetAgentId(string token, out Guid agentId)
    {
        agentId = Guid.Empty;
        var separator = token.IndexOf('.');

        return separator == 32 && Guid.TryParseExact(token.AsSpan(0, separator), "N", out agentId);
    }

    public static bool IsValidAgentToken(string token, string nodeToken, Guid agentId) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(token.Trim()),
            Encoding.UTF8.GetBytes(DeriveAgentToken(nodeToken, agentId))
        );
}