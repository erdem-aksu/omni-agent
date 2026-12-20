using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAutomationRunAppService : IApplicationService
{
    Task<PagedListDto<AutomationRunDto>> GetPagedListAsync(AutomationRunListRequestDto input);

    Task<AutomationRunDto> GetAsync(Guid id);

    Task CancelAsync(Guid id);

    Task CancelAllAsync(Guid agentId);

    Task<AutomationRunReportResultDto> ReportRunForClientAsync(AutomationRunDto input);

    Task HeartbeatRunForClientAsync(Guid id);
}