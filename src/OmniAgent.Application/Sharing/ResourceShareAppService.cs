using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Sharing;

public class ResourceShareAppService : OmniAgentAppService, IResourceShareAppService
{
    private readonly IRepository<ResourceShare, Guid> _resourceShareRepository;
    private readonly ResourceAccessPolicy _resourceAccessPolicy;

    public ResourceShareAppService(
        IRepository<ResourceShare, Guid> resourceShareRepository,
        ResourceAccessPolicy resourceAccessPolicy)
    {
        _resourceShareRepository = resourceShareRepository;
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
    public async Task<ResourceShareDto> GrantAsync(ResourceShareGrantDto input)
    {
        await _resourceAccessPolicy.CheckAsync(
            CurrentUser.GetId(),
            input.ResourceType,
            input.ResourceId,
            ResourceCapability.Share
        );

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