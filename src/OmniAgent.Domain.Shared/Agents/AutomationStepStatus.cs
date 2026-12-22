namespace OmniAgent.Agents;

public enum AutomationStepStatus
{
    Pending = 0,
    Dispatched = 1,
    Running = 2,
    Waiting = 3,
    Failed = 4,
    Completed = 5,
    Cancelled = 6,
    Skipped = 7
}