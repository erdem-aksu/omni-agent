using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentLogAppService : IApplicationService
{
    Task<GridPagedResultDto<AgentLogDto>> GetLogsGridPagedListAsync(Guid agentId, GridPagedResultRequestDto input);

    Task<GridPagedResultDto<AgentAuditLogDto>> GetAuditLogsPagedListAsync(AgentAuditLogRequestDto input);

    Task<List<AgentAuditLogAgentDto>> GetAuditLogAgentsAsync();

    Task CleanAgentLogsAsync(Guid id);

    Task CreateAgentLogForClientAsync(AgentLogUpsertDto input);
}