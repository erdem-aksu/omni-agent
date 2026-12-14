using System;
using System.Security.Cryptography;
using System.Text;

namespace OmniAgent.Agents;

public static class WebhookSignatureValidator
{
    public static string ComputeHmacSha256Hex(string secret, byte[] payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(payload);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool IsValidHubSignature(string secret, byte[] payload, string? headerValue)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(headerValue))
        {
            return false;
        }

        var providedHex = headerValue.Trim();
        if (providedHex.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            providedHex = providedHex["sha256=".Length..];
        }

        if (!IsHexString(providedHex))
        {
            return false;
        }

        var expectedBytes = Encoding.ASCII.GetBytes(ComputeHmacSha256Hex(secret, payload));
        var providedBytes = Encoding.ASCII.GetBytes(providedHex.ToLowerInvariant());
        return providedBytes.Length == expectedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }

    public static bool IsValidToken(string? secret, string? token)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrEmpty(token))
        {
            return false;
        }

        var secretBytes = Encoding.UTF8.GetBytes(secret);
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        return secretBytes.Length == tokenBytes.Length &&
               CryptographicOperations.FixedTimeEquals(secretBytes, tokenBytes);
    }

    private static bool IsHexString(string value)
    {
        if (value.Length == 0 || value.Length % 2 != 0)
        {
            return false;
        }

        foreach (var character in value)
        {
            var isHex = char.IsAsciiHexDigit(character);
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }
}