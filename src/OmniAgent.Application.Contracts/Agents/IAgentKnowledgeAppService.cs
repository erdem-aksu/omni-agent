using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentKnowledgeAppService : IApplicationService
{
    Task<GridPagedResultDto<AgentKnowledgeListDto>> GetKnowledgesGridPagedListAsync(Guid agentId, GridPagedResultRequestDto input);

    Task<AgentKnowledgeDto> GetKnowledgeAsync(Guid id);

    Task UpsertKnowledgeAsync(AgentKnowledgeUpsertDto input);

    Task RebuildKnowledgesAsync(Guid agentId);

    Task DeleteKnowledgeAsync(Guid id);
}