namespace OmniAgent.Agents;

public enum AutomationToolCallDecision
{
    None = 0,
    AllowedByPolicy = 1,
    Approved = 2,
    DeniedByPolicy = 3,
    Rejected = 4,
    Reused = 5
}