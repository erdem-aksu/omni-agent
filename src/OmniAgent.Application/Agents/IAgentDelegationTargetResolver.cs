using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAgentDelegationTargetResolver
{
    Task<Agent> ResolveTargetAsync(Guid userId, Guid targetAgentId);

    Task<List<AutomationRunStartInput>> GetTaskReceivedRunInputsAsync(Guid targetAgentId);

    Task<List<AutomationRunStartInput>> GetEventRunInputsAsync(Guid targetAgentId, string eventName);

    Task<Agent> EnsureCanDelegateAsync(Guid userId, Guid targetAgentId);

    Task<List<Guid>> GetAllowedAgentIdsAsync(Guid userId);
}