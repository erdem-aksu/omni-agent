using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using OmniAgent.Agents;

namespace OmniAgent.Security;

public static class SecurityValidatingSocketsHandler
{
    public static SocketsHttpHandler Create(IConfiguration configuration)
    {
        var allowedPrivateHosts = (configuration["Security:AllowPrivateNetworkHosts"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = async (context, cancellationToken) =>
            {
                var endPoint = context.DnsEndPoint;
                var addresses = await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken);
                var uri = context.InitialRequestMessage.RequestUri!;

                // A different host means a configured proxy, which is trusted and often on the private network.
                var isProxy = !string.Equals(endPoint.Host.Trim('[', ']'), uri.Host.Trim('[', ']'), StringComparison.OrdinalIgnoreCase);

                if (!isProxy && !HttpSecurityValidator.IsAllowedPrivateHost(uri, allowedPrivateHosts))
                {
                    // Validate the very addresses we connect to, so DNS rebinding cannot swap them after the URL check.
                    foreach (var address in addresses)
                    {
                        HttpSecurityValidator.ValidateIpAddress(address);
                    }
                }

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses, endPoint.Port, cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
    }
}