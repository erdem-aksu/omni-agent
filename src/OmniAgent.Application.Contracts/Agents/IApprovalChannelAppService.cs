using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IApprovalChannelAppService : IApplicationService
{
    Task<List<ApprovalChannelSettingsDto>> GetSettingsListAsync();

    Task UpdateSettingsAsync(ApprovalChannelSettingsUpdateDto input);

    Task DeleteSettingsAsync(string channel);

    Task<List<ApprovalChannelDto>> GetListAsync();

    Task<List<AgentApproverDto>> GetApproversAsync(Guid agentId);

    Task UpdateApproversAsync(AgentApproversUpdateDto input);
}