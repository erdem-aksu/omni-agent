using System;

namespace OmniAgent.Agents;

public class AgentActivityDto
{
    public Guid AgentId { get; set; }

    public AgentActivityState State { get; set; } = AgentActivityState.Unknown;

    public string? Title { get; set; }

    public string? Detail { get; set; }

    public Guid? AutomationId { get; set; }

    public Guid? ChatSessionId { get; set; }

    public DateTime SinceUtc { get; set; }

    public DateTime LastSeenUtc { get; set; }
}