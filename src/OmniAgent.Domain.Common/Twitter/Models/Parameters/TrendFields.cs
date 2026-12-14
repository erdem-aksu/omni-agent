using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum TrendFields
{
    [EnumMember(Value = "trend_name")]
    TrendName,

    [EnumMember(Value = "tweet_count")]
    TweetCount
}