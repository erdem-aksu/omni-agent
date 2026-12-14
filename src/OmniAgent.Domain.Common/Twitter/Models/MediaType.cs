using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum MediaType
{
    [EnumMember(Value = "animated_gif")]
    AnimatedGif,

    [EnumMember(Value = "photo")]
    Photo,

    [EnumMember(Value = "video")]
    Video
}