namespace OmniAgent.Twitter.Models;

public class TweetCreateRequest
{
    public string? CardUri { get; set; }

    public string? CommunityId { get; set; }

    public string? DirectMessageDeepLink { get; set; }

    public bool ForSuperFollowersOnly { get; set; }

    public TweetGeo? Geo { get; set; }

    public TweetMedia? Media { get; set; }

    public bool Nullcast { get; set; }

    public TweetPoll? Poll { get; set; }

    public string? QuoteTweetId { get; set; }

    public TweetReply? Reply { get; set; }

    public ReplySettings? ReplySettings { get; set; }

    public string? Text { get; set; }

    public class TweetGeo
    {
        public string? PlaceId { get; set; }
    }

    public class TweetMedia
    {
        public string[]? MediaIds { get; set; }

        public string[]? TaggedUserIds { get; set; }
    }

    public class TweetPoll
    {
        public int DurationMinutes { get; set; }

        public string[] Options { get; set; } = [];

        public ReplySettings? ReplySettings { get; set; }
    }

    public class TweetReply
    {
        public string InReplyToTweetId { get; set; } = null!;

        public string[]? ExcludeReplyUserIds { get; set; }
    }
}