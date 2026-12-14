using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum TweetFields
{
    [EnumMember(Value = "article")]
    Article,

    [EnumMember(Value = "attachments")]
    Attachments,

    [EnumMember(Value = "author_id")]
    AuthorId,

    [EnumMember(Value = "card_uri")]
    CardUri,

    [EnumMember(Value = "community_id")]
    CommunityId,

    [EnumMember(Value = "context_annotations")]
    ContextAnnotations,

    [EnumMember(Value = "conversation_id")]
    ConversationId,

    [EnumMember(Value = "created_at")]
    CreatedAt,

    [EnumMember(Value = "display_text_range")]
    DisplayTextRange,

    [EnumMember(Value = "edit_controls")]
    EditControls,

    [EnumMember(Value = "edit_history_tweet_ids")]
    EditHistoryTweetIds,

    [EnumMember(Value = "entities")]
    Entities,

    [EnumMember(Value = "geo")]
    Geo,

    [EnumMember(Value = "id")]
    Id,

    [EnumMember(Value = "in_reply_to_user_id")]
    InReplyToUserId,

    [EnumMember(Value = "lang")]
    Lang,

    [EnumMember(Value = "media_metadata")]
    MediaMetadata,

    [EnumMember(Value = "non_public_metrics")]
    NonPublicMetrics,

    [EnumMember(Value = "note_tweet")]
    NoteTweet,

    [EnumMember(Value = "organic_metrics")]
    OrganicMetrics,

    [EnumMember(Value = "possibly_sensitive")]
    PossiblySensitive,

    [EnumMember(Value = "promoted_metrics")]
    PromotedMetrics,

    [EnumMember(Value = "public_metrics")]
    PublicMetrics,

    [EnumMember(Value = "referenced_tweets")]
    ReferencedTweets,

    [EnumMember(Value = "reply_settings")]
    ReplySettings,

    [EnumMember(Value = "scopes")]
    Scopes,

    [EnumMember(Value = "source")]
    Source,

    [EnumMember(Value = "text")]
    Text,

    [EnumMember(Value = "withheld")]
    Withheld
}