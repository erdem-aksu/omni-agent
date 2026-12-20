using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Permissions;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

/// <summary>
/// The one place that decides what a role share allows. Chat only uses an agent, so a share is
/// enough; automations operate it (trigger, rerun, resume, cancel), so a share also needs
/// <see cref="OmniAgentPermissions.Agents.TriggerShared"/>.
/// </summary>
public class AgentAccessPolicy : ITransientDependency
{
    private readonly AgentShareAccessChecker _agentShareAccessChecker;
    private readonly IAuthorizationService _authorizationService;

    public AgentAccessPolicy(
        AgentShareAccessChecker agentShareAccessChecker,
        IAuthorizationService authorizationService)
    {
        _agentShareAccessChecker = agentShareAccessChecker;
        _authorizationService = authorizationService;
    }

    public async Task<List<Guid>> GetSharedAgentIdsAsync(Guid userId, AgentAccessLevel level)
    {
        if (level == AgentAccessLevel.Operate
            && !await _authorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.TriggerShared))
        {
            return [];
        }

        return await _agentShareAccessChecker.GetSharedAgentIdsAsync(userId);
    }
}

public enum AgentAccessLevel
{
    /// <summary>Chat: use the agent through a share.</summary>
    Use,

    /// <summary>
    /// Trigger, rerun, resume or cancel automations: operate the agent, which a share only allows
    /// with Agents.TriggerShared.
    /// </summary>
    Operate
}