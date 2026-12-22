using OmniAgent.Localization;

namespace OmniAgent.Agents;

[DisableLocalization]
public enum AgentActivityState
{
    Unknown = 0,

    Idle = 1,

    ExecutingAutomation = 2,

    Chatting = 3,

    Listening = 4,

    Error = 5
}