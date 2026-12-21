using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationEventDispatcher
{
    Task<List<AutomationRun>> StartAsync(
        Guid triggeringAgentId,
        Guid ownerUserId,
        string eventName,
        Dictionary<string, string?> eventData,
        bool includeAllUserAgents,
        Guid? parentRunId = null);
}