using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents.Approvals;

/// <summary>
/// The one rule for deciding an approval, shared by the web page and the channels: the agent owner,
/// a user with <see cref="OmniAgentPermissions.Agents.Approve"/>, or an <see cref="AgentApprover"/>
/// record for the agent. The web user is matched by ABP user id, a channel by its external user and
/// recipient ids.
/// </summary>
public class AgentApprovalAccessPolicy : ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AgentApprover, Guid> _approverRepository;
    private readonly IAuthorizationService _authorizationService;

    public AgentApprovalAccessPolicy(
        IRepository<Agent, Guid> agentRepository,
        IRepository<AgentApprover, Guid> approverRepository,
        IAuthorizationService authorizationService)
    {
        _agentRepository = agentRepository;
        _approverRepository = approverRepository;
        _authorizationService = authorizationService;
    }

    public Task<bool> CanDecideForWebUserAsync(Guid agentId, Guid? userId) =>
        CanDecideAsync(agentId, userId, userId?.ToString(), channel: null, recipientId: null);

    public Task<bool> CanDecideOnChannelAsync(Guid agentId, string channel, string userId, string recipientId) =>
        CanDecideAsync(agentId, userId: null, userId, channel, recipientId);

    public async Task<List<Guid>> GetApproverAgentIdsAsync(Guid userId)
    {
        var approverUserId = userId.ToString();

        return await _approverRepository.AsyncExecuter.ToListAsync(
            (await _approverRepository.GetQueryableAsync())
            .Where(x => x.UserId == approverUserId)
            .Select(x => x.AgentId)
            .Distinct()
        );
    }

    private async Task<bool> CanDecideAsync(
        Guid agentId,
        Guid? userId,
        string? approverUserId,
        string? channel,
        string? recipientId)
    {
        if (userId.HasValue
            && (await _agentRepository.AnyAsync(x => x.Id == agentId && x.UserId == userId)
                || await _authorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Approve)))
        {
            return true;
        }

        return approverUserId != null
               && await _approverRepository.AnyAsync(
                   x => x.AgentId == agentId
                        && x.UserId == approverUserId
                        && (channel == null || (x.Channel == channel && x.RecipientId == recipientId))
               );
    }
}