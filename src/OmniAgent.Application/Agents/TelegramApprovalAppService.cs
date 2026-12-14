using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

// Only the web UI calls this, in process. It has no HTTP endpoint.
[RemoteService(IsEnabled = false)]
public partial class TelegramApprovalAppService : OmniAgentAppService, ITelegramApprovalAppService
{
    private const int MaxApprovers = 20;

    private readonly IRepository<AgentApprover, Guid> _approverRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly TelegramApprovalBotManager _botManager;

    public TelegramApprovalAppService(
        IRepository<AgentApprover, Guid> approverRepository,
        IRepository<Agent, Guid> agentRepository,
        TelegramApprovalBotManager botManager)
    {
        _approverRepository = approverRepository;
        _agentRepository = agentRepository;
        _botManager = botManager;
    }

    [GeneratedRegex(@"^\d+:[A-Za-z0-9_-]{30,}$")]
    private static partial Regex BotTokenPattern();

    [Authorize(OmniAgentPermissions.Settings.Default)]
    public async Task<bool> IsBotConfiguredAsync() => await _botManager.GetTokenAsync() != null;

    [Authorize(OmniAgentPermissions.Settings.Default)]
    [DisableAuditing]
    public async Task SetBotTokenAsync(TelegramApprovalBotUpdateDto input)
    {
        var token = input.Token?.Trim();

        if (!string.IsNullOrEmpty(token))
        {
            if (!BotTokenPattern().IsMatch(token))
            {
                throw new UserFriendlyException(L["TelegramApprovalBotTokenInvalid"]);
            }

            if (await _botManager.IsUsedByAgentAsync(token))
            {
                throw new UserFriendlyException(L["TelegramApprovalBotTokenInUse"]);
            }
        }

        await _botManager.SetTokenAsync(token);
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<List<AgentApproverDto>> GetApproversAsync(Guid agentId)
    {
        await CheckOwnerAsync(agentId);

        return (await _approverRepository.GetListAsync(x => x.AgentId == agentId))
            .Select(x => new AgentApproverDto { TelegramUserId = x.TelegramUserId, TelegramChatId = x.TelegramChatId })
            .ToList();
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task UpdateApproversAsync(AgentApproversUpdateDto input)
    {
        await CheckOwnerAsync(input.AgentId);

        var approvers = input.Approvers
            .Select(x => (x.TelegramUserId, x.TelegramChatId))
            .Distinct()
            .ToList();

        // User ids are positive. Group chat ids are negative.
        if (approvers.Count > MaxApprovers || approvers.Any(x => x.TelegramUserId <= 0 || x.TelegramChatId == 0))
        {
            throw new UserFriendlyException(L["TelegramApproverInvalid"]);
        }

        await _approverRepository.DeleteManyAsync(
            await _approverRepository.GetListAsync(x => x.AgentId == input.AgentId),
            autoSave: true
        );

        await _approverRepository.InsertManyAsync(
            approvers
                .Select(
                    x => new AgentApprover(GuidGenerator.Create())
                    {
                        AgentId = input.AgentId,
                        TelegramUserId = x.TelegramUserId,
                        TelegramChatId = x.TelegramChatId
                    }
                )
                .ToList(),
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