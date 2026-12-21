namespace OmniAgent.Agents;

public enum AutomationRunStartFailureReason
{
    NoSteps,
    MissingTargetAgent,
    TargetAgentNotFound,
    OwnerCannotAccessTargetAgent
}