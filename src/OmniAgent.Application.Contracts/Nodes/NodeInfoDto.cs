using System;

namespace OmniAgent.Nodes;

public class NodeInfoDto
{
    public Guid NodeId { get; set; }

    public string NodeName { get; set; } = null!;

    public NodeKind Kind { get; set; }
}