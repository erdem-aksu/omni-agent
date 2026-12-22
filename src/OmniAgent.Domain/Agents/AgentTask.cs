using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentTask : FullAuditedAggregateRoot<Guid>
{
    public Guid OwnerUserId { get; set; }

    public Guid FromAgentId { get; set; }

    public Agent FromAgent { get; set; } = null!;

    public Guid ToAgentId { get; set; }

    public Agent ToAgent { get; set; } = null!;

    public Guid? ChatSessionId { get; set; }

    public Guid? ParentTaskId { get; set; }

    public Guid CorrelationId { get; set; }

    public string EventName { get; set; } = null!;

    public string TaskText { get; set; } = null!;

    public string? ContextJson { get; set; }

    public AgentTaskStatus Status { get; set; } = AgentTaskStatus.Pending;

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public int Depth { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public AgentTask()
    {
    }

    public AgentTask(Guid id) : base(id)
    {
    }
}