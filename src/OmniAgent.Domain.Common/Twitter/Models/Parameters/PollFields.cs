using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum PollFields
{
    [EnumMember(Value = "duration_minutes")]
    DurationMinutes,

    [EnumMember(Value = "end_datetime")]
    EndDatetime,

    [EnumMember(Value = "id")]
    Id,

    [EnumMember(Value = "options")]
    Options,

    [EnumMember(Value = "voting_status")]
    VotingStatus
}