using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAutomationAppService : IApplicationService
{
    Task<List<ManagedAutomationSummaryDto>> GetListAsync(AutomationListRequestDto input);

    Task<AutomationEditDto> GetForEditAsync(Guid id);

    Task<AutomationEditDto> SaveAsync(AutomationSaveDto input);

    Task DeleteAsync(Guid id);

    Task UpdateAutomationForClientAsync(AutomationUpdateForClientDto input);

    Task TriggerManualAutomationAsync(TriggerManualAutomationRequestDto input);

    Task<AutomationGenerateStepsResultDto> GenerateStepsWithAiAsync(AutomationGenerateStepsDto input);
}