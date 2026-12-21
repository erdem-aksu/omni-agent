using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Timing;

namespace OmniAgent.Sharing;

/// <summary>
/// Single decision point for "can this actor use this capability on this resource?".
/// An owner gets everything the definition allows; everybody else gets the union of the
/// active shares for the user and the user's roles and the capabilities their global
/// permissions grant. Results are memoized for the lifetime of the service instance.
/// </summary>
public class ResourceAccessPolicy : ITransientDependency
{
    private readonly IReadOnlyDictionary<ResourceType, IResourceAccessDefinition> _definitions;
    private readonly IRepository<ResourceShare, Guid> _resourceShareRepository;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly IPermissionChecker _permissionChecker;
    private readonly IClock _clock;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    private readonly ConcurrentDictionary<(Guid UserId, ResourceType ResourceType, Guid ResourceId), bool> _ownerships = new();
    private readonly ConcurrentDictionary<(Guid UserId, ResourceType ResourceType, Guid ResourceId), IReadOnlySet<ResourceCapability>> _capabilities = new();
    private readonly ConcurrentDictionary<(Guid UserId, ResourceType ResourceType, ResourceCapability Capability), List<Guid>> _sharedResourceIds = new();
    private readonly ConcurrentDictionary<Guid, IReadOnlyList<Guid>> _roleIds = new();
    private readonly ConcurrentDictionary<string, bool> _permissions = new(StringComparer.Ordinal);

    public ResourceAccessPolicy(
        IEnumerable<IResourceAccessDefinition> definitions,
        IRepository<ResourceShare, Guid> resourceShareRepository,
        IRepository<IdentityUser, Guid> userRepository,
        IPermissionChecker permissionChecker,
        IClock clock,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _definitions = definitions.ToDictionary(x => x.ResourceType);
        _resourceShareRepository = resourceShareRepository;
        _userRepository = userRepository;
        _permissionChecker = permissionChecker;
        _clock = clock;
        _localizer = localizer;
    }

    public async Task CheckAsync(Guid userId, ResourceType resourceType, Guid resourceId, ResourceCapability capability)
    {
        var capabilities = await GetCapabilitiesAsync(userId, resourceType, resourceId);

        if (!capabilities.Contains(capability))
        {
            throw new AbpAuthorizationException(_localizer["ResourceAccessDenied"]);
        }
    }

    public async Task<IReadOnlySet<ResourceCapability>> GetCapabilitiesAsync(Guid userId, ResourceType resourceType, Guid resourceId)
    {
        var result = await GetCapabilitiesAsync(userId, resourceType, [resourceId]);

        return result[resourceId];
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlySet<ResourceCapability>>> GetCapabilitiesAsync(
        Guid userId,
        ResourceType resourceType,
        IReadOnlyCollection<Guid> resourceIds)
    {
        var results = new Dictionary<Guid, IReadOnlySet<ResourceCapability>>();
        var missing = new List<Guid>();

        foreach (var resourceId in resourceIds.Distinct())
        {
            if (_capabilities.TryGetValue((userId, resourceType, resourceId), out var cached))
            {
                results[resourceId] = cached;
            }
            else
            {
                missing.Add(resourceId);
            }
        }

        if (missing.Count > 0)
        {
            var computed = await ComputeCapabilitiesAsync(userId, resourceType, missing);

            foreach (var (resourceId, capabilities) in computed)
            {
                _capabilities[(userId, resourceType, resourceId)] = capabilities;
                results[resourceId] = capabilities;
            }
        }

        return results;
    }

    private async Task<Dictionary<Guid, IReadOnlySet<ResourceCapability>>> ComputeCapabilitiesAsync(
        Guid userId,
        ResourceType resourceType,
        IReadOnlyCollection<Guid> resourceIds)
    {
        var result = new Dictionary<Guid, IReadOnlySet<ResourceCapability>>(resourceIds.Count);

        if (!_definitions.TryGetValue(resourceType, out var definition))
        {
            foreach (var resourceId in resourceIds)
            {
                result[resourceId] = new HashSet<ResourceCapability>();
            }

            return result;
        }

        var ownedIds = await GetOwnedResourceIdsAsync(definition, userId, resourceIds);
        var nonOwnedIds = new List<Guid>();

        foreach (var resourceId in resourceIds)
        {
            if (ownedIds.Contains(resourceId))
            {
                result[resourceId] = definition.AllowedCapabilities;
            }
            else
            {
                nonOwnedIds.Add(resourceId);
            }
        }

        if (nonOwnedIds.Count == 0)
        {
            return result;
        }

        var shares = await GetSharesAsync(userId, resourceType, nonOwnedIds);
        var sharesByResource = shares.ToLookup(x => x.ResourceId);
        var allowedMask = GetAllowedMask(definition);
        var globalMask = await GetGlobalMaskAsync(definition);

        foreach (var resourceId in nonOwnedIds)
        {
            var granted = (ResourceCapability)0;

            foreach (var share in sharesByResource[resourceId])
            {
                granted |= share.Capabilities;
            }

            granted = (granted | globalMask) & allowedMask;
            var effective = new HashSet<ResourceCapability>();

            foreach (var capability in Enum.GetValues<ResourceCapability>())
            {
                if (granted.HasFlag(capability))
                {
                    effective.Add(capability);
                }
            }

            result[resourceId] = effective;
        }

        return result;
    }

    private static ResourceCapability GetAllowedMask(IResourceAccessDefinition definition)
    {
        var mask = (ResourceCapability)0;

        foreach (var capability in definition.AllowedCapabilities)
        {
            mask |= capability;
        }

        return mask;
    }

    private async Task<ResourceCapability> GetGlobalMaskAsync(IResourceAccessDefinition definition)
    {
        var mask = (ResourceCapability)0;

        foreach (var capability in definition.AllowedCapabilities)
        {
            foreach (var permission in definition.GrantingPermissions(capability))
            {
                if (await IsPermissionGrantedAsync(permission))
                {
                    mask |= capability;
                    break;
                }
            }
        }

        return mask;
    }

    public async Task<bool> IsGrantedForAllAsync(ResourceType resourceType, ResourceCapability capability)
    {
        if (!_definitions.TryGetValue(resourceType, out var definition)
            || !definition.AllowedCapabilities.Contains(capability))
        {
            return false;
        }

        foreach (var permission in definition.GrantingPermissions(capability))
        {
            if (await IsPermissionGrantedAsync(permission))
            {
                return true;
            }
        }

        return false;
    }

    public async Task<List<Guid>> GetSharedResourceIdsAsync(
        Guid userId,
        ResourceType resourceType,
        ResourceCapability capability)
    {
        if (!_definitions.TryGetValue(resourceType, out var definition)
            || !definition.AllowedCapabilities.Contains(capability))
        {
            return [];
        }

        if (_sharedResourceIds.TryGetValue((userId, resourceType, capability), out var cached))
        {
            return cached;
        }

        var sharedResourceIds = (await GetSharesAsync(userId, resourceType, resourceIds: null))
            .GroupBy(x => x.ResourceId)
            .Where(
                group => (group.Aggregate((ResourceCapability)0, (mask, share) => mask | share.Capabilities) & capability)
                         == capability
            )
            .Select(group => group.Key)
            .ToList();

        _sharedResourceIds[(userId, resourceType, capability)] = sharedResourceIds;

        return sharedResourceIds;
    }

    private async Task<List<ResourceShare>> GetSharesAsync(
        Guid userId,
        ResourceType resourceType,
        IReadOnlyCollection<Guid>? resourceIds)
    {
        var roleIds = await GetRoleIdsAsync(userId);
        var now = _clock.Now;

        return await _resourceShareRepository.GetListAsync(
            x => x.ResourceType == resourceType
                 && (resourceIds == null || resourceIds.Contains(x.ResourceId))
                 && (x.ExpiresAt == null || x.ExpiresAt > now)
                 && (x.GranteeType == GranteeType.User && x.GranteeId == userId
                     || x.GranteeType == GranteeType.Role && roleIds.Contains(x.GranteeId))
        );
    }

    private async Task<IReadOnlyList<Guid>> GetRoleIdsAsync(Guid userId)
    {
        if (_roleIds.TryGetValue(userId, out var cached))
        {
            return cached;
        }

        var query = (await _userRepository.GetQueryableAsync())
            .Where(x => x.Id == userId)
            .SelectMany(x => x.Roles)
            .Select(x => x.RoleId)
            .Distinct();

        var roleIds = await _userRepository.AsyncExecuter.ToListAsync(query);

        _roleIds[userId] = roleIds;

        return roleIds;
    }

    private async Task<HashSet<Guid>> GetOwnedResourceIdsAsync(
        IResourceAccessDefinition definition,
        Guid userId,
        IReadOnlyCollection<Guid> resourceIds)
    {
        var ownedIds = new HashSet<Guid>();
        var unknownIds = new List<Guid>();

        foreach (var resourceId in resourceIds)
        {
            if (_ownerships.TryGetValue((userId, definition.ResourceType, resourceId), out var isOwned))
            {
                if (isOwned)
                {
                    ownedIds.Add(resourceId);
                }
            }
            else
            {
                unknownIds.Add(resourceId);
            }
        }

        if (unknownIds.Count == 0)
        {
            return ownedIds;
        }

        var resolvedIds = await definition.GetOwnedResourceIdsAsync(userId, unknownIds);

        foreach (var resourceId in unknownIds)
        {
            var isOwned = resolvedIds.Contains(resourceId);
            _ownerships[(userId, definition.ResourceType, resourceId)] = isOwned;

            if (isOwned)
            {
                ownedIds.Add(resourceId);
            }
        }

        return ownedIds;
    }

    private async Task<bool> IsPermissionGrantedAsync(string permission)
    {
        if (_permissions.TryGetValue(permission, out var cached))
        {
            return cached;
        }

        var granted = await _permissionChecker.IsGrantedAsync(permission);

        _permissions[permission] = granted;

        return granted;
    }
}