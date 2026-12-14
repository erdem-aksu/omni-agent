using System;

namespace OmniAgent.Agents.Jobs;

[Serializable]
public class AgentUpdateJobArgs : AgentJobArgsBase
{
    public AgentStatus NewStatus { get; set; }

    public AgentUpdateJobArgs()
    {
    }

    public AgentUpdateJobArgs(Guid id) : base(id)
    {
    }
}