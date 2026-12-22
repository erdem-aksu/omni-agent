using OmniAgent.Localization;

namespace OmniAgent.Agents;

[DisableLocalization]
public enum ApprovalRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Expired = 3
}