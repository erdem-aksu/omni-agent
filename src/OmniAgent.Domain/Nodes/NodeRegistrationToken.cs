using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Nodes;

public class NodeRegistrationToken : CreationAuditedAggregateRoot<Guid>
{
    [DisableAuditing]
    public string TokenHash { get; set; } = null!;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? UsedAtUtc { get; set; }

    public Guid? NodeId { get; set; }

    public NodeRegistrationToken()
    {
    }

    public NodeRegistrationToken(Guid id) : base(id)
    {
    }
}