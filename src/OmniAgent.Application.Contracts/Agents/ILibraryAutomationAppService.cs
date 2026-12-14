using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface ILibraryAutomationAppService : IApplicationService
{
    Task<GridPagedResultDto<LibraryAutomationListDto>> GetGridPagedListAsync(GridPagedResultRequestDto input);

    Task DeleteAsync(Guid id);

    Task<LibraryAutomationDto> GetLibraryAutomationFromAgentAsync(Guid agentId);

    Task UpdateStatusAsync(Guid templateId, LibraryAutomationStatus status, string? rejectionReason = null);

    Task<LibraryAutomationDto> GetAsync(Guid id);

    Task<LibraryAutomationDto> SaveAsync(LibraryAutomationDto input);
}