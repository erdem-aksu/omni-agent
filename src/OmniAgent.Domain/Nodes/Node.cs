using System;
using System.Collections.Generic;
using OmniAgent.Agents;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Nodes;

public class Node : FullAuditedAggregateRoot<Guid>
{
    public string Name { get; set; } = null!;

    public NodeKind Kind { get; set; }

    public string? Host { get; set; }

    [DisableAuditing]
    public string? Config { get; set; }

    [DisableAuditing]
    public string? Token { get; set; }

    [DisableAuditing]
    public string? TokenHash { get; set; }

    public string? ApiEndpoint { get; set; }

    public string? WebEndpoint { get; set; }

    public string? DockerNetwork { get; set; }

    public string? ContainerImage { get; set; }

    public string? RegistryServerAddress { get; set; }

    public string? RegistryUsername { get; set; }

    [DisableAuditing]
    public string? RegistryPassword { get; set; }

    public DateTime? LastHeartbeatAtUtc { get; set; }

    public string? Version { get; set; }

    public string? Capabilities { get; set; }

    public int MaxAgents { get; set; }

    public List<string> Tags { get; set; } = [];

    public bool IsDisabled { get; set; }

    public DateTime? OfflineSinceUtc { get; set; }

    public bool ReassignAgents { get; set; }

    /// <summary>
    /// Enrolled itself with a registration token, so its workers are started on that machine, not by the server.
    /// </summary>
    public bool IsEnrolled { get; set; }

    public Node()
    {
    }

    public Node(Guid id) : base(id)
    {
    }

    public ICollection<Agent> Agents { get; set; } = new List<Agent>();
}