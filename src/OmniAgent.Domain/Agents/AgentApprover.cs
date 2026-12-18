using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentApprover : CreationAuditedEntity<Guid>
{
    public Guid AgentId { get; set; }

    public string Channel { get; set; } = null!;

    public string UserId { get; set; } = null!;

    public string RecipientId { get; set; } = null!;

    public AgentApprover()
    {
    }

    public AgentApprover(Guid id) : base(id)
    {
    }
}