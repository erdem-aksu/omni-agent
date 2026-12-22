using OmniAgent.Localization;

namespace OmniAgent.Agents;

[DisableLocalization]
public enum AutomationRunStartFailureReason
{
    NoSteps,
    MissingTargetAgent,
    TargetAgentNotFound,
    OwnerCannotAccessTargetAgent
}