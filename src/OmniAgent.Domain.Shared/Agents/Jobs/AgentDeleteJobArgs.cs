using System;

namespace OmniAgent.Agents.Jobs;

[Serializable]
public class AgentDeleteJobArgs : AgentJobArgsBase
{
    public AgentDeleteJobArgs()
    {
    }

    public AgentDeleteJobArgs(Guid id) : base(id)
    {
    }
}