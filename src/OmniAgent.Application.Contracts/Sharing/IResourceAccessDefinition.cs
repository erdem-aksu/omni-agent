using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Sharing;

/// <summary>
/// Describes one shareable resource type: who owns a resource, which capabilities can ever be shared
/// and which global ABP permission caps each capability.
/// </summary>
public interface IResourceAccessDefinition
{
    ResourceType ResourceType { get; }

    Task<IReadOnlySet<Guid>> GetOwnedResourceIdsAsync(Guid userId, IReadOnlyCollection<Guid> resourceIds);

    IReadOnlySet<ResourceCapability> AllowedCapabilities { get; }

    /// <summary>
    /// Global permission that must be granted before a capability can be used. A share never lifts it.
    /// </summary>
    string? RequiredGlobalPermission(ResourceCapability capability);
}