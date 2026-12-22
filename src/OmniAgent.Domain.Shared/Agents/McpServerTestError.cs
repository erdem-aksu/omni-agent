using OmniAgent.Localization;

namespace OmniAgent.Agents;

[DisableLocalization]
public enum McpServerTestError
{
    Timeout = 0,
    Unauthorized = 1,
    HttpError = 2,
    ConnectionFailed = 3,
    Blocked = 4,
    ProcessFailed = 5,
    ProtocolError = 6
}