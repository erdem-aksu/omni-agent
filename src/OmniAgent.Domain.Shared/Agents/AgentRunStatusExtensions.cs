namespace OmniAgent.Agents;

public static class AgentRunStatusExtensions
{
    public static bool IsResumable(this AgentRunStatus status) =>
        status is AgentRunStatus.Failed
            or AgentRunStatus.Cancelled
            or AgentRunStatus.TimedOut
            or AgentRunStatus.BudgetExceeded;
}