using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAgentDelegationTargetResolver
{
    Task<Agent> ResolveTargetAsync(Guid userId, Guid targetAgentId);

    Task<List<Automation>> GetTaskReceivedAutomationsAsync(Guid targetAgentId);

    Task<Agent> EnsureCanDelegateAsync(Guid userId, Guid targetAgentId);

    Task<List<Guid>> GetAllowedAgentIdsAsync(Guid userId);
}