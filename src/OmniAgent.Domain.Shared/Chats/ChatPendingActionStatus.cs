using OmniAgent.Localization;

namespace OmniAgent.Chats;

[DisableLocalization]
public enum ChatPendingActionStatus
{
    Pending = 0,

    Executed = 1,

    Cancelled = 2,

    Failed = 3,

    Expired = 4
}