using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface ILibraryAutomationCreatedAppService : IApplicationService
{
    Task<PagedListDto<LibraryAutomationCreatedDto>> GetCreatedLibraryAutomationsAsync(LibraryAutomationCreatedListRequestDto input);

    Task<LibraryAutomationCreatedDto> GetCreatedLibraryAutomationAsync(Guid id);

    Task<LibraryAutomationCreatedDto> UpdateCreatedLibraryAutomationAsync(Guid id, LibraryAutomationPublishDto input);

    Task<LibraryAutomationCreatedDto> SaveForAgentAsync(Guid agentId, LibraryAutomationPublishDto input);

    Task<LibraryAutomationCreatedDto?> GetForAgentAsync(Guid agentId);

    Task<LibraryAutomationDto> GetForEditAsync(Guid id);

    Task<LibraryAutomationDto> SaveForEditAsync(Guid id, LibraryAutomationDto input);

    Task DeleteCreatedLibraryAutomationAsync(Guid id);
}