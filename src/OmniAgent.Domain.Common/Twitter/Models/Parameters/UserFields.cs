using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum UserFields
{
    [EnumMember(Value = "affiliation")]
    Affiliation,

    [EnumMember(Value = "connection_status")]
    ConnectionStatus,

    [EnumMember(Value = "created_at")]
    CreatedAt,

    [EnumMember(Value = "description")]
    Description,

    [EnumMember(Value = "entities")]
    Entities,

    [EnumMember(Value = "id")]
    Id,

    [EnumMember(Value = "location")]
    Location,

    [EnumMember(Value = "most_recent_tweet_id")]
    MostRecentTweetId,

    [EnumMember(Value = "name")]
    Name,

    [EnumMember(Value = "pinned_tweet_id")]
    PinnedTweetId,

    [EnumMember(Value = "profile_banner_url")]
    ProfileBannerUrl,

    [EnumMember(Value = "profile_image_url")]
    ProfileImageUrl,

    [EnumMember(Value = "protected")]
    Protected,

    [EnumMember(Value = "public_metrics")]
    PublicMetrics,

    [EnumMember(Value = "receives_your_dm")]
    ReceivesYourDm,

    [EnumMember(Value = "subscription_type")]
    SubscriptionType,

    [EnumMember(Value = "url")]
    Url,

    [EnumMember(Value = "username")]
    Username,

    [EnumMember(Value = "verified")]
    Verified,

    [EnumMember(Value = "verified_followers_count")]
    VerifiedFollowersCount,

    [EnumMember(Value = "verified_type")]
    VerifiedType,

    [EnumMember(Value = "withheld")]
    Withheld
}