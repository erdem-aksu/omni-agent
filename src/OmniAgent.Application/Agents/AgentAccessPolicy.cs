using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Permissions;
using OmniAgent.Sharing;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

/// <summary>
/// Agent-specific front of <see cref="ResourceAccessPolicy"/>: resolves what a user may do with an
/// agent and keeps agents that need host access or can reach other agents out of share-based use.
/// </summary>
public class AgentAccessPolicy : ITransientDependency
{
    private readonly ResourceAccessPolicy _resourceAccessPolicy;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<AgentMcpServer, Guid> _agentMcpServerRepository;
    private readonly AgentHostAccessChecker _agentHostAccessChecker;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IAuthorizationService _authorizationService;

    public AgentAccessPolicy(
        ResourceAccessPolicy resourceAccessPolicy,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<AgentMcpServer, Guid> agentMcpServerRepository,
        AgentHostAccessChecker agentHostAccessChecker,
        AgentPluginManager agentPluginManager,
        IAuthorizationService authorizationService)
    {
        _resourceAccessPolicy = resourceAccessPolicy;
        _agentPluginRepository = agentPluginRepository;
        _agentMcpServerRepository = agentMcpServerRepository;
        _agentHostAccessChecker = agentHostAccessChecker;
        _agentPluginManager = agentPluginManager;
        _authorizationService = authorizationService;
    }

    public async Task<AgentAccessScope> GetScopeAsync(Guid userId, ResourceCapability capability)
    {
        var canAccessAll = await _resourceAccessPolicy.IsGrantedForAllAsync(ResourceType.Agent, capability);
        var sharedAgentIds = await _resourceAccessPolicy.GetSharedResourceIdsAsync(userId, ResourceType.Agent, capability);

        return new AgentAccessScope(canAccessAll, await FilterUsableAsync(sharedAgentIds));
    }

    private bool ReachesOtherAgents(string pluginName) =>
        _agentPluginManager.GetPluginDefinition(pluginName)?.ReachesOtherAgents == true;

    private async Task<List<Guid>> FilterUsableAsync(List<Guid> agentIds)
    {
        if (agentIds.Count == 0)
        {
            return [];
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
}

public sealed record AgentAccessScope(bool CanAccessAll, List<Guid> SharedAgentIds);
