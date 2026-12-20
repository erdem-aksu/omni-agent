using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAutomationAppService : IApplicationService
{
    Task<AutomationPagedListDto> GetPagedListAsync(AutomationListRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetAgentSelectListAsync(AutomationAgentSelectRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetTargetAgentSelectListAsync(GridPagedResultRequestDto input);

    Task<List<NameValueDto<Guid>>> GetDelegationTargetAgentsAsync();

    Task<AutomationEditDto> GetForEditAsync(Guid id);

    Task<AutomationEditDto> SaveAsync(AutomationSaveDto input);

    Task DeleteAsync(Guid id);

    Task UpdateAutomationForClientAsync(AutomationUpdateForClientDto input);

    Task ApprovePlanAsync(Guid id);

    Task TriggerManualAutomationAsync(TriggerManualAutomationRequestDto input);

    Task RerunAsync(Guid runId);

    Task ResumeAsync(Guid runId);

    Task<AutomationGenerateStepsResultDto> GenerateStepsWithAiAsync(AutomationGenerateStepsDto input);
}