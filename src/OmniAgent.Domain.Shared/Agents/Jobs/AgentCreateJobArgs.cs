using System;

namespace OmniAgent.Agents.Jobs;

[Serializable]
public class AgentCreateJobArgs : AgentJobArgsBase
{
    public bool ShouldStart { get; set; } = true;

    public AgentCreateJobArgs()
    {
    }

    public AgentCreateJobArgs(Guid id) : base(id)
    {
    }

    public AgentCreateJobArgs(Guid id, bool shouldStart) : base(id)
    {
        ShouldStart = shouldStart;
    }
}