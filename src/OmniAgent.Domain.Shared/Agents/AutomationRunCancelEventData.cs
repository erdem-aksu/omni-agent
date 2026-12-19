using System;

namespace OmniAgent.Agents;

public class AutomationRunCancelEventData
{
    public Guid AgentId { get; set; }

    public Guid? RunId { get; set; }
}