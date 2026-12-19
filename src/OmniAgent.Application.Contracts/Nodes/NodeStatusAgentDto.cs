using System;
using OmniAgent.Agents;

namespace OmniAgent.Nodes;

public class NodeStatusAgentDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public AgentStatus Status { get; set; }

    public string? ContainerState { get; set; }
}