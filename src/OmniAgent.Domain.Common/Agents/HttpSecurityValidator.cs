using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace OmniAgent.Agents;

public static class HttpSecurityValidator
{
    private const int MaxRequestSize = 10 * 1024 * 1024; // 10MB
    private const int MaxResponseSize = 10 * 1024 * 1024; // 10MB

    public static string[] GetAllowedPrivateHosts(IConfiguration configuration) =>
        (configuration["Security:AllowPrivateNetworkHosts"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static Task ValidateUrlAsync(string url) => ValidateUrlAsync(url, null);

    public static async Task ValidateUrlAsync(string url, IReadOnlyCollection<string>? allowedPrivateHosts)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("URL cannot be null or empty", nameof(url));
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException("Invalid URL format", nameof(url));
        }

        if (uri.Scheme != "http" && uri.Scheme != "https")
        {
            throw new ArgumentException("Only HTTP and HTTPS protocols are allowed", nameof(url));
        }

        var host = uri.Host.ToLowerInvariant();

        if (IsAllowedPrivateHost(uri, allowedPrivateHosts))
        {
            return;
        }

        if (host == "localhost" || host == "127.0.0.1" || host.StartsWith("127.") ||
            host == "::1" || host == "ip6-localhost" || host == "ip6-loopback")
        {
            throw new ArgumentException("Access to localhost is not allowed", nameof(url));
        }

        if (IPAddress.TryParse(host, out var directIpAddress))
        {
            ValidateIpAddress(directIpAddress);
        }

        try
        {
            var hostAddresses = await Dns.GetHostAddressesAsync(uri.Host);

            foreach (var ipAddress in hostAddresses)
            {
                ValidateIpAddress(ipAddress);
            }
        }
        catch (SocketException)
        {
            throw new ArgumentException("Unable to resolve host", nameof(url));
        }

        if (!IPAddress.TryParse(host, out _))
        {
            if (host.EndsWith(".local") ||
                host.EndsWith(".internal") ||
                host.Contains(".local.") ||
                host.Contains(".internal.") ||
                host == "broadcasthost" ||
                host.StartsWith("internal-"))
            {
                throw new ArgumentException("Access to internal network resources is not allowed", nameof(url));
            }
        }
    }

    public static bool IsAllowedPrivateHost(Uri uri, IReadOnlyCollection<string>? allowedPrivateHosts)
    {
        if (allowedPrivateHosts == null)
        {
            return false;
        }

        foreach (var allowed in allowedPrivateHosts)
        {
            var entry = allowed?.Trim().ToLowerInvariant();

            if (!string.IsNullOrEmpty(entry) &&
                (entry == uri.Host.ToLowerInvariant() || entry == uri.Authority.ToLowerInvariant()))
            {
                return true;
            }
        }

        return false;
    }

    public static void ValidateIpAddress(IPAddress ipAddress)
    {
        if (ipAddress.IsIPv4MappedToIPv6)
        {
            ValidateIpAddress(ipAddress.MapToIPv4());
            return;
        }

        if (ipAddress.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ipAddress.GetAddressBytes();

            if (bytes[0] == 127 ||
                bytes[0] == 10 ||
                (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                (bytes[0] == 192 && bytes[1] == 168) ||
                (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) ||
                (bytes[0] == 169 && bytes[1] == 254) ||
                (bytes[0] >= 224 && bytes[0] <= 239) ||
                bytes[0] == 0 ||
                (bytes[0] == 255 && bytes[1] == 255 && bytes[2] == 255 && bytes[3] == 255))
            {
                throw new ArgumentException("Access to internal network resources is not allowed");
            }
        }
        else if (ipAddress.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = ipAddress.GetAddressBytes();

            if (ipAddress.Equals(IPAddress.IPv6Any) ||
                (bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0 && bytes[3] == 0 &&
                 bytes[4] == 0 && bytes[5] == 0 && bytes[6] == 0 && bytes[7] == 0 &&
                 bytes[8] == 0 && bytes[9] == 0 && bytes[10] == 0 && bytes[11] == 0 &&
                 bytes[12] == 0 && bytes[13] == 0 && bytes[14] == 0 && bytes[15] == 1) ||
                ((bytes[0] & 0xFF) == 0xFE && (bytes[1] & 0xC0) == 0x80) ||
                (bytes[0] & 0xFE) == 0xFC ||
                bytes[0] == 0xFF)
            {
                throw new ArgumentException("Access to internal network resources is not allowed");
            }
        }
    }

    public static void ValidateRequestBody(string content)
    {
        if (!string.IsNullOrEmpty(content) && Encoding.UTF8.GetByteCount(content) > MaxRequestSize)
        {
            throw new ArgumentException($"Request body size exceeds maximum allowed size of {MaxRequestSize / 1024 / 1024}MB");
        }
    }

    public static void ValidateHeader(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(key) ||
            key.Contains('\r') || key.Contains('\n') ||
            value?.Contains('\r') == true || value?.Contains('\n') == true)
        {
            throw new ArgumentException("Invalid header format");
        }

        var lowerKey = key.ToLowerInvariant();

        if (lowerKey is "host" or "cookie")
        {
            throw new ArgumentException($"Setting '{key}' header is not allowed");
        }
    }

    public static int GetMaxResponseSize()
    {
        return MaxResponseSize;
    }
}