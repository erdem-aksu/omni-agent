using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Sharing;

/// <summary>
/// Describes one shareable resource type: who owns a resource, which capabilities can ever be shared
/// and which global ABP permissions grant each capability.
/// </summary>
public interface IResourceAccessDefinition
{
    ResourceType ResourceType { get; }

    Task<IReadOnlySet<Guid>> GetOwnedResourceIdsAsync(Guid userId, IReadOnlyCollection<Guid> resourceIds);

    IReadOnlySet<ResourceCapability> AllowedCapabilities { get; }

    /// <summary>
    /// Global permissions that grant the capability on every resource. Any one of them is enough,
    /// and a share grants the same capability independently of them.
    /// </summary>
    IReadOnlyList<string> GrantingPermissions(ResourceCapability capability);
}
