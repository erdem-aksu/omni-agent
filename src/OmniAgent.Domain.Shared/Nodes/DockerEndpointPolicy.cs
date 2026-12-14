using System;

namespace OmniAgent.Nodes;

public static class DockerEndpointPolicy
{
    public static bool IsAllowed(string? host) => Uri.TryCreate(host, UriKind.Absolute, out var endpoint) && IsAllowed(endpoint);

    // The Docker API grants root on the machine, so plain text is accepted only when it never leaves it.
    public static bool IsAllowed(Uri endpoint) =>
        endpoint.Scheme is "https" or "npipe" or "unix"
        || (endpoint.Scheme is "http" or "tcp" && endpoint.IsLoopback);
}