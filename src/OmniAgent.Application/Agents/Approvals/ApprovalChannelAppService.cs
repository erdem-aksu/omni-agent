using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;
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
    private readonly ApprovalChannelSettingManager _settingManager;
    private readonly IEnumerable<IApprovalChannel> _channels;

    public ApprovalChannelAppService(
        IRepository<AgentApprover, Guid> approverRepository,
        IRepository<Agent, Guid> agentRepository,
        ApprovalChannelSettingManager settingManager,
        IEnumerable<IApprovalChannel> channels)
    {
        _approverRepository = approverRepository;
        _agentRepository = agentRepository;
        _settingManager = settingManager;
        _channels = channels;
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task<List<ApprovalChannelSettingsDto>> GetSettingsListAsync()
    {
        var result = new List<ApprovalChannelSettingsDto>();

        foreach (var channel in _channels)
        {
            var values = await _settingManager.GetAsync(channel.Name);

            result.Add(
                new ApprovalChannelSettingsDto
                {
                    Name = channel.Name,
                    DisplayName = channel.DisplayName.Localize(StringLocalizerFactory).Value,
                    Description = channel.Description?.Localize(StringLocalizerFactory).Value,
                    IsConfigured = values.Count > 0,
                    Settings = channel.Settings
                        .Select(
                            x => new ApprovalChannelSettingDto
                            {
                                Name = x.Name,
                                DisplayName = x.DisplayName.Localize(StringLocalizerFactory).Value,
                                IsSecret = x.IsSecret,
                                HasValue = values.ContainsKey(x.Name),
                                Value = x.IsSecret ? null : values.GetValueOrDefault(x.Name)
                            }
                        )
                        .ToList()
                }
            );
        }

        return result;
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    [DisableAuditing]
    public async Task UpdateSettingsAsync(ApprovalChannelSettingsUpdateDto input)
    {
        var channel = GetChannel(input.Channel);
        var current = await _settingManager.GetAsync(channel.Name);

        // An empty secret keeps the saved one, so the form never has to show it.
        var values = channel.Settings.ToDictionary(
            x => x.Name,
            x => input.Values.GetValueOrDefault(x.Name)?.Trim() is { Length: > 0 } value
                ? value
                : x.IsSecret ? current.GetValueOrDefault(x.Name) ?? string.Empty : string.Empty
        );

        await channel.ValidateSettingsAsync(values);
        await _settingManager.SetAsync(channel.Name, values);
    }

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public Task DeleteSettingsAsync(string channel) =>
        _settingManager.SetAsync(GetChannel(channel).Name, new Dictionary<string, string>());

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<List<ApprovalChannelDto>> GetListAsync()
    {
        var result = new List<ApprovalChannelDto>();

        foreach (var channel in _channels)
        {
            result.Add(
                new ApprovalChannelDto
                {
                    Name = channel.Name,
                    DisplayName = channel.DisplayName.Localize(StringLocalizerFactory).Value,
                    UserIdLabel = channel.UserIdLabel.Localize(StringLocalizerFactory).Value,
                    RecipientIdLabel = channel.RecipientIdLabel.Localize(StringLocalizerFactory).Value,
                    ApproversHelp = channel.ApproversHelp?.Localize(StringLocalizerFactory).Value,
                    IsConfigured = await _settingManager.IsConfiguredAsync(channel.Name)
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

        var channels = _channels.ToDictionary(x => x.Name);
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

    private IApprovalChannel GetChannel(string name) =>
        _channels.FirstOrDefault(x => x.Name == name) ?? throw new EntityNotFoundException(typeof(IApprovalChannel), name);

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