using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum ReplySettings
{
    [EnumMember(Value = "everyone")]
    Everyone,

    [EnumMember(Value = "mentionedUsers")]
    MentionedUsers,

    [EnumMember(Value = "following")]
    Following,

    [EnumMember(Value = "other")]
    Other,

    [EnumMember(Value = "subscribers")]
    Subscribers,

    [EnumMember(Value = "verified")]
    Verified
}