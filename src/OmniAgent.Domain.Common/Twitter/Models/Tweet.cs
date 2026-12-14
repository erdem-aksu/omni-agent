using System;
using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class Tweet
{
    public TweetAttachments? Attachments { get; set; }

    public string AuthorId { get; set; } = null!;

    public string CommunityId { get; set; } = null!;

    public List<ContextAnnotation>? ContextAnnotations { get; set; }

    public string ConversationId { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public EditControls? EditControls { get; set; }

    public List<string>? EditHistoryTweetIds { get; set; }

    public FullTextEntities? Entities { get; set; }

    public Geo? Geo { get; set; }

    public string Id { get; set; } = null!;

    public string? InReplyToUserId { get; set; }

    public string Lang { get; set; } = null!;

    public NonPublicMetrics NonPublicMetrics { get; set; } = new();

    public NoteTweet? NoteTweet { get; set; }

    public OrganicMetrics OrganicMetrics { get; set; } = new();

    public bool PossiblySensitive { get; set; }

    public TweetPromotedMetrics PromotedMetrics { get; set; } = new();

    public TweetPublicMetrics PublicMetrics { get; set; } = new();

    public List<ReferencedTweet>? ReferencedTweets { get; set; }

    public ReplySettings? ReplySettings { get; set; }

    public TweetScopes? Scopes { get; set; }

    public string? Source { get; set; }

    public string Text { get; set; } = null!;

    public string Username { get; set; } = null!;

    public TweetWithheld? Withheld { get; set; }
}