using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAutomationAppService : IApplicationService
{
    Task<AutomationPagedListDto> GetPagedListAsync(AutomationListRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetTargetAgentSelectListAsync(GridPagedResultRequestDto input);

    Task<List<AutomationDto>> GetForAgentAsync(Guid agentId);

    Task<List<NameValueDto<Guid>>> GetDelegationTargetAgentsAsync();

    Task<AutomationUpsertDto> GetForEditAsync(Guid id);

    Task<AutomationUpsertDto> SaveAsync(AutomationSaveDto input);

    Task DeleteAsync(Guid id);

    Task ApprovePlanAsync(Guid id);

    Task TriggerManualAutomationAsync(TriggerManualAutomationRequestDto input);

    Task<PagedListDto<AutomationRunDto>> GetRunsAsync(AutomationRunListRequestDto input);

    Task<AutomationRunDto> GetRunAsync(Guid id);

    Task RerunAsync(Guid runId);

    Task ResumeAsync(Guid runId);

    Task CancelRunAsync(Guid runId);

    Task<AutomationGenerateStepsResultDto> GenerateStepsWithAiAsync(AutomationGenerateStepsDto input);
}