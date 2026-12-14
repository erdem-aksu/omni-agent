using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum PlaceFields
{
    [EnumMember(Value = "contained_within")]
    ContainedWithin,

    [EnumMember(Value = "country")]
    Country,

    [EnumMember(Value = "country_code")]
    CountryCode,

    [EnumMember(Value = "full_name")]
    FullName,

    [EnumMember(Value = "geo")]
    Geo,

    [EnumMember(Value = "id")]
    Id,

    [EnumMember(Value = "name")]
    Name,

    [EnumMember(Value = "place_type")]
    PlaceType
}