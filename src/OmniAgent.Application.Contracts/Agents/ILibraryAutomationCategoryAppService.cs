using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface ILibraryAutomationCategoryAppService : IApplicationService
{
    Task<List<LibraryAutomationCategoryDto>> GetListAsync(bool includeInactive);
}