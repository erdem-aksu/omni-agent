using System;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAgentPresenceStore
{
    Task<AgentPresenceStatus> GetStatusAsync(Guid agentId);

    Task SetOnlineAsync(Guid agentId, string connectionId);

    Task SetOfflineAsync(Guid agentId, string connectionId);
}