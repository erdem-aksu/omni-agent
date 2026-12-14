using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum ConnectionStatus
{
    [EnumMember(Value = "follow_request_received")]
    FollowRequestReceived,

    [EnumMember(Value = "follow_request_sent")]
    FollowRequestSent,

    [EnumMember(Value = "blocking")]
    Blocking,

    [EnumMember(Value = "followed_by")]
    FollowedBy,

    [EnumMember(Value = "following")]
    Following,

    [EnumMember(Value = "muting")]
    Muting
}