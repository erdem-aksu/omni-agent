using System;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Text;

namespace OmniAgent.Nodes;

public static class NodeContainerConfig
{
    public const string LabelName = "omni-agent.node-config";

    public static string GetImage(Node node) =>
        string.IsNullOrWhiteSpace(node.ContainerImage) ? "omni-agent" : node.ContainerImage;

    public static string GetFingerprint(Node node)
    {
        var payload = string.Join('\n', GetImage(node), node.ApiEndpoint, node.WebEndpoint, node.DockerNetwork, node.Token);

        return Convert.ToHexString(XxHash64.Hash(Encoding.UTF8.GetBytes(payload)));
    }

    public static bool IsCurrent(Node node, IDictionary<string, string>? labels) =>
        labels != null && labels.TryGetValue(LabelName, out var fingerprint) && fingerprint == GetFingerprint(node);
}