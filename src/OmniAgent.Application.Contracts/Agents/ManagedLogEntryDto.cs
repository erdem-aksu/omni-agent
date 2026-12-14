using System;

namespace OmniAgent.Agents;

public class ManagedLogEntryDto
{
    public Guid AgentId { get; set; }

    public DateTime CreationTime { get; set; }

    public string Message { get; set; } = null!;
}