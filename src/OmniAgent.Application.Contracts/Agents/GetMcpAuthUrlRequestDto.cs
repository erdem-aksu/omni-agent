using System;

namespace OmniAgent.Agents;

public class GetMcpAuthUrlRequestDto
{
    public Guid? AgentId { get; set; }

    public string Endpoint { get; set; } = null!;
}
