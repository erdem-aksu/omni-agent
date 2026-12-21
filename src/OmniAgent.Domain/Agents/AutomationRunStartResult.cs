namespace OmniAgent.Agents;

public record AutomationRunStartResult(AutomationRun? Run, AutomationRunStartFailureReason? FailureReason)
{
    public static AutomationRunStartResult Started(AutomationRun run) => new(run, null);

    public static AutomationRunStartResult Failed(AutomationRunStartFailureReason reason) => new(null, reason);
}