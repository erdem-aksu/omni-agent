using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Permissions;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentShareAppService : OmniAgentAppService, IAgentShareAppService
{
    private readonly IRepository<AgentShare, Guid> _agentShareRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<IdentityRole, Guid> _roleRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly AgentShareAccessChecker _agentShareAccessChecker;

    public AgentShareAppService(
        IRepository<AgentShare, Guid> agentShareRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<IdentityRole, Guid> roleRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        AgentPluginManager agentPluginManager,
        AgentShareAccessChecker agentShareAccessChecker)
    {
        _agentShareAccessChecker = agentShareAccessChecker;
        _agentPluginRepository = agentPluginRepository;
        _agentPluginManager = agentPluginManager;
        _agentShareRepository = agentShareRepository;
        _agentRepository = agentRepository;
        _roleRepository = roleRepository;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AgentSharingDto> GetAsync(Guid agentId)
    {
        await CheckCanShareAsync(agentId);

        var sharedRoleIds = (await _agentShareRepository.GetListAsync(x => x.AgentId == agentId))
            .Select(x => x.RoleId)
            .ToList();

        var roles = await GetVisibleRolesAsync(sharedRoleIds);
        var plugins = await _agentPluginRepository.GetListAsync(x => x.AgentId == agentId && x.IsEnabled);

        return new AgentSharingDto
        {
            AgentId = agentId,
            BlockingPlugins = plugins
                .Select(x => _agentPluginManager.GetPluginDefinition(x.PluginName))
                .Where(x => x is { ReachesOtherAgents: true })
                .Select(x => x!.DisplayName.Localize(StringLocalizerFactory).Value)
                .ToList(),
            Roles = roles
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(
                    x => new AgentSharingRoleDto
                    {
                        RoleId = x.Id,
                        Name = x.Name,
                        IsShared = sharedRoleIds.Contains(x.Id)
                    }
                )
                .ToList()
        };
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task UpdateAsync(AgentSharingUpdateDto input)
    {
        await CheckCanShareAsync(input.AgentId);

        var roleIds = input.RoleIds.Distinct().ToList();
        var shares = await _agentShareRepository.GetListAsync(x => x.AgentId == input.AgentId);
        var sharedRoleIds = shares.Select(x => x.RoleId).ToHashSet();
        var visibleRoleIds = (await GetVisibleRolesAsync(sharedRoleIds.ToList())).Select(x => x.Id).ToHashSet();

        if (!roleIds.All(visibleRoleIds.Contains))
        {
            throw new EntityNotFoundException(typeof(IdentityRole));
        }

        await _agentShareRepository.DeleteManyAsync(shares.Where(x => !roleIds.Contains(x.RoleId)).ToList());

        await _agentShareRepository.InsertManyAsync(
            roleIds
                .Where(x => !sharedRoleIds.Contains(x))
                .Select(x => new AgentShare(GuidGenerator.Create()) { AgentId = input.AgentId, RoleId = x })
                .ToList()
        );

        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    private async Task<List<IdentityRole>> GetVisibleRolesAsync(List<Guid> sharedRoleIds)
    {
        if (await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Roles.Default))
        {
            return await _roleRepository.GetListAsync();
        }

        var ownRoleIds = await _agentShareAccessChecker.GetRoleIdsAsync(CurrentUser.GetId());

        return await _roleRepository.GetListAsync(x => ownRoleIds.Contains(x.Id) || sharedRoleIds.Contains(x.Id));
    }

    private async Task CheckCanShareAsync(Guid agentId)
    {
        var canManageAgents = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        if (!await _agentRepository.AnyAsync(x => x.Id == agentId && (canManageAgents || x.UserId == userId)))
        {
            throw new EntityNotFoundException(typeof(Agent), agentId);
        }
    }
}