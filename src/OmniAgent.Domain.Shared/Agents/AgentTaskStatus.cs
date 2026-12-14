namespace OmniAgent.Agents;

public enum AgentTaskStatus
{
    Pending = 0,

    Delivered = 1,

    Running = 2,

    Completed = 3,

    Failed = 4,

    TimedOut = 5,

    Cancelled = 6,

    Expired = 7
}