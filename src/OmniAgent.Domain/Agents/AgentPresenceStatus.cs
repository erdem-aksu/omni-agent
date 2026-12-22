using OmniAgent.Localization;

namespace OmniAgent.Agents;

/// <summary>
/// What is known about an agent connection; <see cref="Unknown"/> is not the same as offline.
/// </summary>
[DisableLocalization]
public enum AgentPresenceStatus
{
    Unknown,
    Online,
    Offline
}