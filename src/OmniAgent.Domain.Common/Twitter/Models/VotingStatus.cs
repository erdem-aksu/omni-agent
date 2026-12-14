using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum VotingStatus
{
    [EnumMember(Value = "open")]
    Open,

    [EnumMember(Value = "closed")]
    Closed
}