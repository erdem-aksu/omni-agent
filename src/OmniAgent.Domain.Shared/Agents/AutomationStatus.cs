namespace OmniAgent.Agents;

public enum AutomationStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Failed = 3,
    AwaitingPlanApproval = 4,
    Cancelled = 5
}