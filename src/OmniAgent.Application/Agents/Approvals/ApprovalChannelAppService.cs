using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Agents.Approvals;

// Only the web UI calls this, in process. It has no HTTP endpoint.
[RemoteService(IsEnabled = false)]
public class ApprovalChannelAppService : OmniAgentAppService, IApprovalChannelAppService
{
    private const int MaxApprovers = 20;

    private readonly IRepository<AgentApprover, Guid> _approverRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly ApprovalChannelManager _channelManager;

    public ApprovalChannelAppService(
        IRepository<AgentApprover, Guid> approverRepository,
        IRepository<Agent, Guid> agentRepository,
        AgentPluginManager agentPluginManager,
        ApprovalChannelManager channelManager)
    {
        _approverRepository = approverRepository;
        _agentRepository = agentRepository;
        _agentPluginManager = agentPluginManager;
        _channelManager = channelManager;
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<List<ApprovalChannelDto>> GetListAsync()
    {
        var result = new List<ApprovalChannelDto>();

        foreach (var channel in _channelManager.Channels)
        {
            result.Add(
                new ApprovalChannelDto
                {
                    Name = channel.Name,
                    DisplayName = _agentPluginManager.GetPluginDefinition(channel.Name)!.DisplayName.Localize(StringLocalizerFactory).Value,
                    UserIdLabel = channel.UserIdLabel.Localize(StringLocalizerFactory).Value,
                    RecipientIdLabel = channel.RecipientIdLabel.Localize(StringLocalizerFactory).Value,
                    ApproversHelp = channel.ApproversHelp?.Localize(StringLocalizerFactory).Value,
                    IsConfigured = await _channelManager.FindAsync(channel, CurrentUser.GetId(), CurrentTenant.Id) != null
                }
            );
        }

        return result;
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<List<AgentApproverDto>> GetApproversAsync(Guid agentId)
    {
        await CheckOwnerAsync(agentId);

        return (await _approverRepository.GetListAsync(x => x.AgentId == agentId))
            .Select(x => new AgentApproverDto { Channel = x.Channel, UserId = x.UserId, RecipientId = x.RecipientId })
            .ToList();
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task UpdateApproversAsync(AgentApproversUpdateDto input)
    {
        await CheckOwnerAsync(input.AgentId);

        var channels = _channelManager.Channels.ToDictionary(x => x.Name);
        var approvers = input.Approvers
            .Select(x => (x.Channel, UserId: x.UserId?.Trim() ?? string.Empty, RecipientId: x.RecipientId?.Trim() ?? string.Empty))
            .Distinct()
            .ToList();

        if (approvers.Count > MaxApprovers
            || approvers.Any(x => !channels.TryGetValue(x.Channel, out var channel) || !channel.IsValidApprover(x.UserId, x.RecipientId)))
        {
            throw new UserFriendlyException(L["ApproverInvalid"]);
        }

        await _approverRepository.DeleteAsync(x => x.AgentId == input.AgentId, autoSave: true);

        await _approverRepository.InsertManyAsync(
            approvers.Select(
                x => new AgentApprover(GuidGenerator.Create())
                {
                    AgentId = input.AgentId,
                    Channel = x.Channel,
                    UserId = x.UserId,
                    RecipientId = x.RecipientId
                }
            ),
            autoSave: true
        );
    }

    // Deliberately the owner alone: no permission lets somebody else pick who approves for an agent.
    private async Task CheckOwnerAsync(Guid agentId)
    {
        var userId = CurrentUser.GetId();

        if (!await _agentRepository.AnyAsync(x => x.Id == agentId && x.UserId == userId))
        {
            throw new EntityNotFoundException(typeof(Agent), agentId);
        }
    }
}