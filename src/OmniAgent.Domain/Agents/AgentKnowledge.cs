using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentKnowledge : AuditedAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public string Title { get; set; } = null!;

    [DisableAuditing]
    public string Content { get; set; } = null!;

    public string? Source { get; set; }

    public int ChunkSize { get; set; }

    public int VectorSize { get; set; }

    public Agent Agent { get; set; } = null!;

    public AgentKnowledge()
    {
    }

    public AgentKnowledge(Guid id) : base(id)
    {
    }
}