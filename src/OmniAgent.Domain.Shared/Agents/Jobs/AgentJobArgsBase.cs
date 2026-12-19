using System;

namespace OmniAgent.Agents.Jobs;

[Serializable]
public abstract class AgentJobArgsBase
{
    public const string LockResource = $"agent:{{{nameof(Id)}}}";

    public Guid Id { get; set; }

    protected AgentJobArgsBase()
    {
    }

    protected AgentJobArgsBase(Guid id)
    {
        Id = id;
    }
}