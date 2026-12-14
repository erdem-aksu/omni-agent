using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentApprover : CreationAuditedEntity<Guid>
{
    public Guid AgentId { get; set; }

    public long TelegramUserId { get; set; }

    public long TelegramChatId { get; set; }

    public AgentApprover()
    {
    }

    public AgentApprover(Guid id) : base(id)
    {
    }
}