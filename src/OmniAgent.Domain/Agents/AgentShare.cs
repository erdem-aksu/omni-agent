using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentShare : CreationAuditedEntity<Guid>
{
    public Guid AgentId { get; set; }

    public Guid RoleId { get; set; }

    public AgentShare()
    {
    }

    public AgentShare(Guid id) : base(id)
    {
    }
}