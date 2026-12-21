using System;

namespace OmniAgent.Agents;

public class AgentRunCancelEventData
{
    public Guid AgentId { get; set; }

    public Guid? RunId { get; set; }
}