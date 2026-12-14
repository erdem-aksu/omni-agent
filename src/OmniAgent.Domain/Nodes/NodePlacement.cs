using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using OmniAgent.Agents;

namespace OmniAgent.Nodes;

public static class NodePlacement
{
    public static bool IsAvailable(Node node) => !node.IsDisabled && node.OfflineSinceUtc == null;

    public static bool HasCapacity(Node node, int agentCount) => node.MaxAgents <= 0 || agentCount < node.MaxAgents;

    public static List<string> GetMissingTags(Node node, IEnumerable<string> requiredTags) =>
        requiredTags.Except(node.Tags).ToList();

    // Plugins are only checked once the node has reported which ones it supports.
    public static List<string> GetMissingPlugins(Node node, List<string> requiredPlugins)
    {
        var capabilities = ParseCapabilities(node.Capabilities);

        return capabilities.Count == 0 || capabilities.Contains("plugins:unknown")
            ? []
            : requiredPlugins.Where(x => !capabilities.Contains(x)).ToList();
    }

    public static List<string> GetRequiredPlugins(IEnumerable<AgentPlugin> plugins) =>
        plugins
            .Where(x => x.IsEnabled)
            .Select(x => x.PluginName.ToLowerInvariant())
            .Distinct()
            .ToList();

    private static HashSet<string> ParseCapabilities(string? capabilities)
    {
        if (string.IsNullOrWhiteSpace(capabilities))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(capabilities);

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return document.RootElement
                .EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()!.ToLowerInvariant())
                .ToHashSet();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}