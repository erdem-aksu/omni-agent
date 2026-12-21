using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Users;

namespace OmniAgent.Sharing;

public class ResourceShareAppService : OmniAgentAppService, IResourceShareAppService
{
    private readonly IRepository<ResourceShare, Guid> _resourceShareRepository;
    private readonly IRepository<IdentityRole, Guid> _roleRepository;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly IReadOnlyDictionary<ResourceType, IResourceAccessDefinition> _definitions;
    private readonly ResourceAccessPolicy _resourceAccessPolicy;

    public ResourceShareAppService(
        IRepository<ResourceShare, Guid> resourceShareRepository,
        IRepository<IdentityRole, Guid> roleRepository,
        IRepository<IdentityUser, Guid> userRepository,
        IEnumerable<IResourceAccessDefinition> definitions,
        ResourceAccessPolicy resourceAccessPolicy)
    {
        _resourceShareRepository = resourceShareRepository;
        _roleRepository = roleRepository;
        _userRepository = userRepository;
        _definitions = definitions.ToDictionary(x => x.ResourceType);
        _resourceAccessPolicy = resourceAccessPolicy;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<List<ResourceShareDto>> GetListAsync(ResourceShareListRequestDto input)
    {
        await _resourceAccessPolicy.CheckAsync(
            CurrentUser.GetId(),
            input.ResourceType,
            input.ResourceId,
            ResourceCapability.Share
        );

        var shares = await _resourceShareRepository.GetListAsync(
            x => x.ResourceType == input.ResourceType && x.ResourceId == input.ResourceId
        );

        return shares.Select(Map).ToList();
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<ResourceShareOptionsDto> GetOptionsAsync(ResourceShareListRequestDto input)
    {
        await _resourceAccessPolicy.CheckAsync(
            CurrentUser.GetId(),
            input.ResourceType,
            input.ResourceId,
            ResourceCapability.Share
        );

        if (!_definitions.TryGetValue(input.ResourceType, out var definition))
        {
            throw new UserFriendlyException(L["ShareCapabilityNotAllowed"]);
        }

        var shares = await _resourceShareRepository.GetListAsync(
            x => x.ResourceType == input.ResourceType && x.ResourceId == input.ResourceId
        );

        var roles = await GetVisibleRolesAsync(
            shares.Where(x => x.GranteeType == GranteeType.Role).Select(x => x.GranteeId).ToHashSet()
        );
        var users = await GetVisibleUsersAsync(
            shares.Where(x => x.GranteeType == GranteeType.User).Select(x => x.GranteeId).ToHashSet()
        );

        return new ResourceShareOptionsDto
        {
            AllowedCapabilities = definition.AllowedCapabilities.Aggregate(
                (ResourceCapability)0,
                (mask, capability) => mask | capability
            ),
            Grantees =
            [
                .. roles
                    .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new ResourceShareGranteeDto { GranteeType = GranteeType.Role, GranteeId = x.Id, Name = x.Name }),
                .. users
                    .OrderBy(x => x.UserName, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new ResourceShareGranteeDto { GranteeType = GranteeType.User, GranteeId = x.Id, Name = x.UserName })
            ]
        };
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<ResourceShareDto> GrantAsync(ResourceShareGrantDto input)
    {
        await _resourceAccessPolicy.CheckAsync(
            CurrentUser.GetId(),
            input.ResourceType,
            input.ResourceId,
            ResourceCapability.Share
        );

        await ValidateGrantAsync(input);

        var share = await _resourceShareRepository.FindAsync(
            x => x.ResourceType == input.ResourceType
                 && x.ResourceId == input.ResourceId
                 && x.GranteeType == input.GranteeType
                 && x.GranteeId == input.GranteeId
        );

        if (share == null)
        {
            share = new ResourceShare(GuidGenerator.Create())
            {
                ResourceType = input.ResourceType,
                ResourceId = input.ResourceId,
                GranteeType = input.GranteeType,
                GranteeId = input.GranteeId,
                Capabilities = input.Capabilities,
                ExpiresAt = input.ExpiresAt
            };

            await _resourceShareRepository.InsertAsync(share);
        }
        else
        {
            share.Capabilities = input.Capabilities;
            share.ExpiresAt = input.ExpiresAt;

            await _resourceShareRepository.UpdateAsync(share);
        }

        return Map(share);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task RevokeAsync(Guid id)
    {
        var share = await _resourceShareRepository.GetAsync(id);

        await _resourceAccessPolicy.CheckAsync(
            CurrentUser.GetId(),
            share.ResourceType,
            share.ResourceId,
            ResourceCapability.Share
        );

        await _resourceShareRepository.DeleteAsync(share);
    }

    private async Task<List<IdentityRole>> GetVisibleRolesAsync(HashSet<Guid> sharedRoleIds)
    {
        if (await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Roles.Default))
        {
            return await _roleRepository.GetListAsync();
        }

        var userId = CurrentUser.GetId();
        var ownRoleIds = await _userRepository.AsyncExecuter.ToListAsync(
            (await _userRepository.GetQueryableAsync())
            .Where(x => x.Id == userId)
            .SelectMany(x => x.Roles)
            .Select(x => x.RoleId)
        );

        var sharedIds = sharedRoleIds.ToList();

        return await _roleRepository.GetListAsync(x => ownRoleIds.Contains(x.Id) || sharedIds.Contains(x.Id));
    }

    private async Task<List<IdentityUser>> GetVisibleUsersAsync(HashSet<Guid> sharedUserIds)
    {
        if (await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Users.Default))
        {
            return await _userRepository.GetListAsync();
        }

        var sharedIds = sharedUserIds.ToList();

        return sharedIds.Count == 0
            ? []
            : await _userRepository.GetListAsync(x => sharedIds.Contains(x.Id));
    }

    private async Task ValidateGrantAsync(ResourceShareGrantDto input)
    {
        if (!_definitions.TryGetValue(input.ResourceType, out var definition)
            || !IsSubsetOfAllowed(input.Capabilities, definition.AllowedCapabilities))
        {
            throw new UserFriendlyException(L["ShareCapabilityNotAllowed"]);
        }

        if (input.ExpiresAt.HasValue && input.ExpiresAt.Value <= Clock.Now)
        {
            throw new UserFriendlyException(L["ShareExpiresAtMustBeInTheFuture"]);
        }

        if (input.GranteeType == GranteeType.Role)
        {
            await _roleRepository.GetAsync(input.GranteeId);
        }
        else
        {
            await _userRepository.GetAsync(input.GranteeId);
        }
    }

    private static bool IsSubsetOfAllowed(ResourceCapability capabilities, IReadOnlySet<ResourceCapability> allowed)
    {
        var allowedMask = allowed.Aggregate((ResourceCapability)0, (mask, capability) => mask | capability);

        return (capabilities & ~allowedMask) == 0;
    }

    private static ResourceShareDto Map(ResourceShare share) => new()
    {
        Id = share.Id,
        ResourceType = share.ResourceType,
        ResourceId = share.ResourceId,
        GranteeType = share.GranteeType,
        GranteeId = share.GranteeId,
        Capabilities = share.Capabilities,
        ExpiresAt = share.ExpiresAt,
        CreationTime = share.CreationTime
    };
}