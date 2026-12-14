using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.AuditLogs;

public interface IAuditLogAppService : IApplicationService
{
    Task<GridPagedResultDto<AuditLogDto>> GetGridPagedListAsync(GridPagedResultRequestDto input);
}