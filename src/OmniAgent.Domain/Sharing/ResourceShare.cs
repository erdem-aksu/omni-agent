using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Sharing;

public class ResourceShare : CreationAuditedEntity<Guid>
{
    public ResourceType ResourceType { get; set; }

    public Guid ResourceId { get; set; }

    public GranteeType GranteeType { get; set; }

    public Guid GranteeId { get; set; }

    public ResourceCapability Capabilities { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public ResourceShare()
    {
    }

    public ResourceShare(Guid id) : base(id)
    {
    }
}