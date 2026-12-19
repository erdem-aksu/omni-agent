using System;
using System.Collections.Generic;

namespace OmniAgent.Nodes;

public class NodeStatusDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public NodeKind Kind { get; set; }

    public string? Host { get; set; }

    public bool IsDisabled { get; set; }

    public bool IsOnline { get; set; }

    public DateTime? LastHeartbeatAtUtc { get; set; }

    public List<string> Capabilities { get; set; } = [];

    public int AgentCount { get; set; }

    public int RunningCount { get; set; }

    public int StoppedCount { get; set; }

    public int ErrorCount { get; set; }

    public int TotalCount { get; set; }

    public List<NodeStatusAgentDto> Agents { get; set; } = [];
}