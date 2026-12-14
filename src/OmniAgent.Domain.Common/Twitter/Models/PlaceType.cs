using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum PlaceType
{
    [EnumMember(Value = "poi")]
    Poi,

    [EnumMember(Value = "neighborhood")]
    Neighborhood,

    [EnumMember(Value = "city")]
    City,

    [EnumMember(Value = "admin")]
    Admin,

    [EnumMember(Value = "country")]
    Country,

    [EnumMember(Value = "unknown")]
    Unknown
}