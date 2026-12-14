using System;

namespace OmniAgent.Agents;

public class AgentAuditLogRequestDto
{
    public int? Skip { get; set; }

    public int? Top { get; set; }

    public Guid? AgentId { get; set; }

    public string? Text { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }
}