using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

[DisableAuditing]
public sealed class AgentLog : CreationAuditedAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public string Message { get; set; } = null!;

    public Agent Agent { get; set; } = null!;

    public AgentLog()
    {
    }

    public AgentLog(Guid id) : base(id)
    {
    }
}