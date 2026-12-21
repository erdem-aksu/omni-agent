using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class ApprovalRequest : FullAuditedAggregateRoot<Guid>
{
    public string ExternalId { get; set; } = null!;

    public Guid? AgentId { get; set; }

    public Guid? NodeId { get; set; }

    public Guid? ChatSessionId { get; set; }

    public Guid? OwnerUserId { get; set; }

    public string? PluginName { get; set; }

    public string Action { get; set; } = null!;

    public bool AnswerRequired { get; set; }

    public string? Answer { get; set; }

    public ApprovalRequestStatus Status { get; set; }

    public DateTime RequestedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? DecidedAtUtc { get; set; }

    public Guid? DecidedById { get; set; }
}