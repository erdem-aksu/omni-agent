using System;

namespace OmniAgent.Agents;

public class AgentMcpAuthUrlDto
{
    public Guid StateKey { get; set; }

    public string Url { get; set; } = null!;
}