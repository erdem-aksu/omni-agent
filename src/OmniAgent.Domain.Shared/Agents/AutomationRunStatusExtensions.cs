namespace OmniAgent.Agents;

public static class AutomationRunStatusExtensions
{
    public static bool IsResumable(this AutomationRunStatus status) =>
        status is AutomationRunStatus.Failed
            or AutomationRunStatus.Cancelled
            or AutomationRunStatus.TimedOut
            or AutomationRunStatus.BudgetExceeded;
}