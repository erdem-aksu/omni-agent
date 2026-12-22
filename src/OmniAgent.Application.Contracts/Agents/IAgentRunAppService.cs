using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentRunAppService : IApplicationService
{
    Task<PagedListDto<AgentRunDto>> GetPagedListAsync(AgentRunListRequestDto input);

    Task<AgentRunDto> GetAsync(Guid id);

    Task CancelAsync(Guid id);

    Task CancelAllAsync(Guid agentId);

    Task<AgentRunReportResultDto> ReportRunForClientAsync(AgentRunDto input);

    Task<AgentRunHeartbeatResultDto> HeartbeatRunForClientAsync(Guid id);
}