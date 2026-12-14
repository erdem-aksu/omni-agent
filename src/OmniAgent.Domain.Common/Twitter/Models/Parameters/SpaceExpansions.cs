using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum SpaceExpansions
{
    [EnumMember(Value = "creator_id")]
    CreatorId,

    [EnumMember(Value = "host_ids")]
    HostIds,

    [EnumMember(Value = "invited_user_ids")]
    InvitedUserIds,

    [EnumMember(Value = "speaker_ids")]
    SpeakerIds,

    [EnumMember(Value = "topic_ids")]
    TopicIds
}