using System;

namespace OmniAgent.Sharing;

public class ResourceShareDto
{
    public Guid Id { get; set; }

    public ResourceType ResourceType { get; set; }

    public Guid ResourceId { get; set; }

    public GranteeType GranteeType { get; set; }

    public Guid GranteeId { get; set; }

    public ResourceCapability Capabilities { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime CreationTime { get; set; }
}

public class ResourceShareListRequestDto
{
    public ResourceType ResourceType { get; set; }

    public Guid ResourceId { get; set; }
}

public class ResourceShareGrantDto
{
    public ResourceType ResourceType { get; set; }

    public Guid ResourceId { get; set; }

    public GranteeType GranteeType { get; set; }

    public Guid GranteeId { get; set; }

    public ResourceCapability Capabilities { get; set; }

    public DateTime? ExpiresAt { get; set; }
}