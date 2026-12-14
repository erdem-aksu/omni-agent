using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface ILibraryAutomationPublicAppService : IApplicationService
{
    Task<PagedListDto<LibraryAutomationPublicListDto>> GetPublicListAsync(LibraryAutomationListRequestDto input);

    Task<LibraryAutomationPublicDto> GetPublicAsync(Guid id);

    Task<LibraryAutomationCloneResultDto> CloneToAgentAsync(LibraryAutomationCloneDto input);

    Task<AutomationRecipeDto> ExportAsync(Guid agentId);

    Task<AutomationRecipeDto> ExportLibraryItemAsync(Guid libraryAutomationId);

    Task<Guid> ImportAsync(AutomationRecipeDto recipe);
}