using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class ApprovalTelegramMessage : CreationAuditedEntity<Guid>
{
    public Guid ApprovalRequestId { get; set; }

    public Guid AgentId { get; set; }

    public string NonceHash { get; set; } = null!;

    public long ChatId { get; set; }

    public int? MessageId { get; set; }

    public ApprovalTelegramMessage()
    {
    }

    public ApprovalTelegramMessage(Guid id) : base(id)
    {
    }
}