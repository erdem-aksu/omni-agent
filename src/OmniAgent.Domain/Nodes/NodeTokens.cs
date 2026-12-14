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
}