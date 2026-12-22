namespace OmniAgent.Agents;

public enum AgentRunStatus
{
    Running = 0,
    Completed = 1,
    Failed = 2,
    Cancelled = 3,
    TimedOut = 4,
    BudgetExceeded = 5
}