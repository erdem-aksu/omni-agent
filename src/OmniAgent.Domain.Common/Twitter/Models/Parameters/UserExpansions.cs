using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum UserExpansions
{
    [EnumMember(Value = "affiliation.user_id")]
    AffiliationUserId,

    [EnumMember(Value = "most_recent_tweet_id")]
    MostRecentTweetId,

    [EnumMember(Value = "pinned_tweet_id")]
    PinnedTweetId
}