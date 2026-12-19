using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Data;
using Volo.Abp;

namespace OmniAgent.Agents;

internal static class McpServerSecrets
{
    private static readonly string[] OAuthTokenProperties = ["OAuthAccessToken", "OAuthRefreshToken", "OAuthClientId"];

    public static void Mask(AgentMcpServerDto server)
    {
        server.Headers = server.Headers?.Select(x => new NameValueDto(x.Name, string.Empty)).ToList();

        foreach (var property in OAuthTokenProperties)
        {
            server.ExtraProperties.Remove(property);
        }
    }

    public static void Strip(AgentMcpServerDto server)
    {
        Mask(server);
        server.ExtraProperties.Clear();
    }

    public static List<NameValue>? MergeHeaders(AgentMcpServerUpsertDto input, AgentMcpServer? existing)
    {
        // Saved values must never be sent to another address than the one they were entered for.
        var savedHeaders = existing != null && existing.Endpoint == input.Endpoint && existing.TransportType == input.TransportType
            ? existing.Headers
            : null;

        return input.Headers?.Select(
            x => new NameValue(
                x.Name,
                !string.IsNullOrEmpty(x.Value)
                    ? x.Value
                    : savedHeaders?.FirstOrDefault(e => string.Equals(e.Name, x.Name, StringComparison.OrdinalIgnoreCase))?.Value ?? string.Empty
            )
        ).ToList() ?? savedHeaders;
    }
}