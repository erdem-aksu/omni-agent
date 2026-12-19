using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentMemoryStore
{
    Task<List<AgentMemoryEntry>> GetAllAsync(Guid agentId);

    Task SaveAsync(Guid agentId, string key, string value);

    Task DeleteAsync(Guid agentId, string key);
}