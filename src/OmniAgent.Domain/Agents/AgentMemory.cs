using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentMemory : AuditedAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public string Key { get; set; } = null!;

    public string Value { get; set; } = null!;

    public Agent Agent { get; set; } = null!;

    public AgentMemory()
    {
    }

    public AgentMemory(Guid id) : base(id)
    {
    }
}