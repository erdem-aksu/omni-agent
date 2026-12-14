using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAgentModelProviderDefinitionResolver
{
    Task<AgentModelProviderDefinition?> ResolveDefinitionAsync(string? providerId);

    Task<List<AgentModelProviderDefinition>> GetDbDefinitionsAsync();
}