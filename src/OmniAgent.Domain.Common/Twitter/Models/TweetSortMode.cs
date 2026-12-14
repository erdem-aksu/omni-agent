using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models;

public enum TweetSortMode
{
    [EnumMember(Value = "recency")]
    Recency,

    [EnumMember(Value = "relevancy")]
    Relevancy
}