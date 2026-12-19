using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace OmniAgent.Agents;

public class AgentShareAccessChecker : ITransientDependency
{
    private readonly IRepository<AgentShare, Guid> _agentShareRepository;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<AgentMcpServer, Guid> _agentMcpServerRepository;
    private readonly AgentHostAccessChecker _agentHostAccessChecker;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IAuthorizationService _authorizationService;

    public AgentShareAccessChecker(
        IRepository<AgentShare, Guid> agentShareRepository,
        IRepository<IdentityUser, Guid> userRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<AgentMcpServer, Guid> agentMcpServerRepository,
        AgentHostAccessChecker agentHostAccessChecker,
        AgentPluginManager agentPluginManager,
        IAuthorizationService authorizationService)
    {
        _agentShareRepository = agentShareRepository;
        _userRepository = userRepository;
        _agentPluginRepository = agentPluginRepository;
        _agentMcpServerRepository = agentMcpServerRepository;
        _agentHostAccessChecker = agentHostAccessChecker;
        _agentPluginManager = agentPluginManager;
        _authorizationService = authorizationService;
    }

    /// <summary>
    /// Agents the current user may use through a role share. Ownership is not considered here.
    /// An agent that can reach the owner's other agents is never usable through a share.
    /// Roles are read from the database so that removing a member takes effect immediately.
    /// </summary>
    public async Task<List<Guid>> GetSharedAgentIdsAsync(Guid userId)
    {
        var roleIds = await GetRoleIdsQueryAsync(userId);

        var agentIds = await _agentShareRepository.AsyncExecuter.ToListAsync(
            (await _agentShareRepository.GetQueryableAsync())
            .Where(x => roleIds.Contains(x.RoleId))
            .Select(x => x.AgentId)
            .Distinct()
        );

        if (agentIds.Count == 0)
        {
            return agentIds;
        }

        var plugins = await _agentPluginRepository.AsyncExecuter.ToListAsync(
            (await _agentPluginRepository.GetQueryableAsync())
            .Where(x => agentIds.Contains(x.AgentId) && x.IsEnabled)
            .Select(x => new { x.AgentId, x.PluginName })
        );

        var blockedAgentIds = plugins
            .Where(x => ReachesOtherAgents(x.PluginName))
            .Select(x => x.AgentId)
            .ToHashSet();

        if (!await _authorizationService.IsGrantedAsync(OmniAgentPermissions.AgentHostAccess))
        {
            var stdioAgentIds = await _agentMcpServerRepository.AsyncExecuter.ToListAsync(
                (await _agentMcpServerRepository.GetQueryableAsync())
                .Where(x => agentIds.Contains(x.AgentId) && x.TransportType == AgentMcpTransportType.Stdio)
                .Select(x => x.AgentId)
            );

            blockedAgentIds.UnionWith(stdioAgentIds);
            blockedAgentIds.UnionWith(
                plugins.Where(x => _agentHostAccessChecker.RequiresHostAccess(x.PluginName)).Select(x => x.AgentId)
            );
        }

        return agentIds.Where(x => !blockedAgentIds.Contains(x)).ToList();
    }

    public bool ReachesOtherAgents(string pluginName) =>
        _agentPluginManager.GetPluginDefinition(pluginName)?.ReachesOtherAgents == true;

    public async Task<List<Guid>> GetRoleIdsAsync(Guid userId) =>
        await _userRepository.AsyncExecuter.ToListAsync(await GetRoleIdsQueryAsync(userId));

    private async Task<IQueryable<Guid>> GetRoleIdsQueryAsync(Guid userId) =>
        (await _userRepository.GetQueryableAsync())
        .Where(x => x.Id == userId)
        .SelectMany(x => x.Roles)
        .Select(x => x.RoleId);
}