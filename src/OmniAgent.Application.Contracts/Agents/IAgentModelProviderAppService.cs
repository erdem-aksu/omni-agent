using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentModelProviderAppService : IApplicationService
{
    Task<List<AgentModelProviderDefinitionDto>> GetListAsync();

    Task<AgentModelProviderDefinitionDto> UpsertAsync(AgentModelProviderUpsertDto input);

    Task DeleteAsync(Guid id);
}