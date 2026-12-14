using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.EventLogs;

public interface IEventLogAppService : IApplicationService
{
    Task<GridPagedResultDto<EventLogDto>> GetGridPagedListAsync(GridPagedResultRequestDto input);
}