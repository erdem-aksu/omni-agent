using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentModelProviderAppService : IApplicationService
{
    Task<List<AgentModelProviderDefinitionDto>> GetBuiltInListAsync(string? search);

    Task<PagedListDto<AgentModelProviderDefinitionDto>> GetPagedListAsync(PagedListRequestDto input);

    Task<AgentModelProviderDefinitionDto> GetAsync(Guid id);

    Task<AgentModelProviderDefinitionDto> UpsertAsync(AgentModelProviderUpsertDto input);

    Task DeleteAsync(Guid id);
}