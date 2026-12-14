using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface ITelegramApprovalAppService : IApplicationService
{
    Task<bool> IsBotConfiguredAsync();

    Task SetBotTokenAsync(TelegramApprovalBotUpdateDto input);

    Task<List<AgentApproverDto>> GetApproversAsync(Guid agentId);

    Task UpdateApproversAsync(AgentApproversUpdateDto input);
}