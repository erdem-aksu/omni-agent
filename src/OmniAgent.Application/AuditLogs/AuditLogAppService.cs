using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Data;
using OmniAgent.Permissions;
using Volo.Abp.Auditing;
using Volo.Abp.AuditLogging;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.AuditLogs;

[Authorize(OmniAgentPermissions.AuditLogs)]
[DisableAuditing]
public class AuditLogAppService : OmniAgentAppService, IAuditLogAppService
{
    private readonly IRepository<AuditLog, Guid> _auditLogRepository;

    public AuditLogAppService(IRepository<AuditLog, Guid> auditLogRepository)
    {
        _auditLogRepository = auditLogRepository;
    }

    public async Task<GridPagedResultDto<AuditLogDto>> GetGridPagedListAsync(GridPagedResultRequestDto input)
    {
        return await _auditLogRepository.ToPagedResultAsync<AuditLog, AuditLogDto>(input, AppObjectMapper);
    }
}