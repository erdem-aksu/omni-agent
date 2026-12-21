namespace OmniAgent.Agents;

/// <summary>
/// What is known about an agent connection; <see cref="Unknown"/> is not the same as offline.
/// </summary>
public enum AgentPresenceStatus
{
    Unknown,
    Online,
    Offline
}