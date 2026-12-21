using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OmniAgent.Sharing;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents.Approvals;

/// <summary>
/// The one rule for deciding an approval, shared by the web page and the channels: the owner of the
/// automation that requested it, the Approve capability on the agent (owner, a share, or
/// Agents.Approve), or an <see cref="AgentApprover"/> record for the agent. The web user is matched
/// by ABP user id, a channel by its external user and recipient ids.
/// </summary>
public class AgentApprovalAccessPolicy : ITransientDependency
{
    private readonly ResourceAccessPolicy _resourceAccessPolicy;
    private readonly IRepository<AgentApprover, Guid> _approverRepository;

    public AgentApprovalAccessPolicy(
        ResourceAccessPolicy resourceAccessPolicy,
        IRepository<AgentApprover, Guid> approverRepository)
    {
        _resourceAccessPolicy = resourceAccessPolicy;
        _approverRepository = approverRepository;
    }

    public Task<bool> CanDecideForWebUserAsync(ApprovalRequest request, Guid? userId) =>
        CanDecideAsync(request, userId, userId?.ToString(), channel: null, recipientId: null);

    public Task<bool> CanDecideOnChannelAsync(ApprovalRequest request, string channel, string userId, string recipientId) =>
        CanDecideAsync(request, userId: null, userId, channel, recipientId);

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
        ApprovalRequest request,
        Guid? userId,
        string? approverUserId,
        string? channel,
        string? recipientId)
    {
        if (userId.HasValue && request.OwnerUserId == userId)
        {
            return true;
        }

        if (request.AgentId is not { } agentId)
        {
            return false;
        }

        if (userId.HasValue
            && (await _resourceAccessPolicy.GetCapabilitiesAsync(userId.Value, ResourceType.Agent, agentId))
            .Contains(ResourceCapability.Approve))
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
