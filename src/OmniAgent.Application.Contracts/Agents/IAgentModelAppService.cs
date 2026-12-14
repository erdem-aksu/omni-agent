using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentModelAppService : IApplicationService
{
    Task<List<AgentFunctionDto>> AvailableFunctionsAsync(AgentAvailableFunctionsRequestDto input);

    Task<Dictionary<string, Dictionary<AgentModelType, List<NameValueDto>>>> AvailableModelsAsync(AgentAvailableModelRequestDto input);

    Task<List<AgentModelProviderDefinitionDto>> GetProviderDefinitionsAsync();
}