using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class ApprovalNotification : CreationAuditedEntity<Guid>
{
    public Guid ApprovalRequestId { get; set; }

    public Guid AgentId { get; set; }

    public string Channel { get; set; } = null!;

    public string AccountId { get; set; } = null!;

    public string RecipientId { get; set; } = null!;

    public string NonceHash { get; set; } = null!;

    public string? ExternalMessageId { get; set; }

    public ApprovalNotification()
    {
    }

    public ApprovalNotification(Guid id) : base(id)
    {
    }
}