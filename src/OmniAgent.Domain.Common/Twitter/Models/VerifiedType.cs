using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum VerifiedType
{
    [EnumMember(Value = "blue")]
    Blue,

    [EnumMember(Value = "government")]
    Government,

    [EnumMember(Value = "business")]
    Business,

    [EnumMember(Value = "none")]
    None
}