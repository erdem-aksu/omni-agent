using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentTaskDto : FullAuditedEntityDto<Guid>
{
    public Guid OwnerUserId { get; set; }

    public Guid FromAgentId { get; set; }

    public string? FromAgentName { get; set; }

    public Guid ToAgentId { get; set; }

    public string? ToAgentName { get; set; }

    public Guid? ChatSessionId { get; set; }

    public Guid? ParentTaskId { get; set; }

    public Guid CorrelationId { get; set; }

    public string EventName { get; set; } = null!;

    public string TaskText { get; set; } = null!;

    public string? ContextJson { get; set; }

    public AgentTaskStatus Status { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public int Depth { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public DateTime? CompletedAt { get; set; }
}