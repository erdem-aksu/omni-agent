using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentAppService : IApplicationService
{
    Task<AgentGridPagedResultDto> GetGridPagedListAsync(AgentGridPagedResultRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetUserSelectListAsync(GridPagedResultRequestDto input);

    Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input);

    Task<AgentDto> GetAsync(Guid id);

    Task<AgentDto> UpsertAsync(AgentUpsertDto input);

    Task DeleteAsync(Guid id);

    Task UpgradeAllAgentVersionsAsync();

    Task UpgradeAgentVersionAsync(Guid id);

    Task StartAgentAsync(Guid id);

    Task StopAgentAsync(Guid id);

    Task<AgentDto> GetForClientAsync(Guid id);

    Task<string> GetContainerLogsAsync(Guid id, int tail = 200);

    Task<string> RegenerateClientTokenAsync(Guid id);
}