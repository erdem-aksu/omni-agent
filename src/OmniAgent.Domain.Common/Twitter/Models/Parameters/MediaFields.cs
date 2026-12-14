using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum MediaFields
{
    [EnumMember(Value = "alt_text")]
    AltText,

    [EnumMember(Value = "duration_ms")]
    DurationMs,

    [EnumMember(Value = "height")]
    Height,

    [EnumMember(Value = "media_key")]
    MediaKey,

    [EnumMember(Value = "non_public_metrics")]
    NonPublicMetrics,

    [EnumMember(Value = "organic_metrics")]
    OrganicMetrics,

    [EnumMember(Value = "preview_image_url")]
    PreviewImageUrl,

    [EnumMember(Value = "promoted_metrics")]
    PromotedMetrics,

    [EnumMember(Value = "public_metrics")]
    PublicMetrics,

    [EnumMember(Value = "type")]
    Type,

    [EnumMember(Value = "url")]
    Url,

    [EnumMember(Value = "variants")]
    Variants,

    [EnumMember(Value = "width")]
    Width
}