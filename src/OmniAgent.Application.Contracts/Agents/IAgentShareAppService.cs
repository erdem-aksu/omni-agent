using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentShareAppService : IApplicationService
{
    Task<AgentSharingDto> GetAsync(Guid agentId);

    Task UpdateAsync(AgentSharingUpdateDto input);
}