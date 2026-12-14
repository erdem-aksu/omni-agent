using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class AgentModelProvider : FullAuditedAggregateRoot<Guid>
{
    public string Slug { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string? Description { get; set; }

    public string ProtocolKind { get; set; } = null!;

    public string? DefaultEndpoint { get; set; }

    public string? ModelsEndpoint { get; set; }

    public AgentModelModality Modalities { get; set; }

    public bool IsEnabled { get; set; } = true;

    public bool SupportsFunctionCalling { get; set; } = true;

    public bool SupportsStreaming { get; set; } = true;

    public int ContextLength { get; set; }

    public AgentModelProvider()
    {
    }

    public AgentModelProvider(Guid id) : base(id)
    {
    }
}