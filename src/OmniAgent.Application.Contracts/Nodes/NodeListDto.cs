using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Nodes;

public class NodeListDto : AuditedEntityDto<Guid>
{
    public string Name { get; set; } = null!;

    public NodeKind Kind { get; set; }

    public string? Host { get; set; }

    public DateTime? LastHeartbeatAtUtc { get; set; }

    public string? Version { get; set; }

    public string? Capabilities { get; set; }

    public int MaxAgents { get; set; }

    public List<string> Tags { get; set; } = [];

    public bool IsDisabled { get; set; }

    public DateTime? OfflineSinceUtc { get; set; }

    public bool ReassignAgents { get; set; }

    public bool IsEnrolled { get; set; }

    public int AgentsCount { get; set; }
}