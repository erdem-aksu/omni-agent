using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentMemoryAppService : IApplicationService
{
    Task<List<AgentMemoryDto>> GetAllForClientAsync(AgentMemoryClientRequestDto input);

    Task SaveForClientAsync(AgentMemorySaveForClientDto input);

    Task DeleteForClientAsync(AgentMemoryClientRequestDto input);
}