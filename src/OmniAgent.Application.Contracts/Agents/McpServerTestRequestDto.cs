using System;

namespace OmniAgent.Agents;

public class McpServerTestRequestDto
{
    public Guid? AgentId { get; set; }

    public AgentMcpServerUpsertDto Server { get; set; } = null!;
}