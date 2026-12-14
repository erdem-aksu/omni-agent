using System.Runtime.Serialization;

namespace OmniAgent.Twitter.Models.Parameters;

public enum TweetExpansions
{
    [EnumMember(Value = "article.cover_media")]
    ArticleCoverMedia,

    [EnumMember(Value = "article.media_entities")]
    ArticleMediaEntities,

    [EnumMember(Value = "attachments.media_keys")]
    AttachmentsMediaKeys,

    [EnumMember(Value = "attachments.media_source_tweet")]
    AttachmentsMediaSourceTweet,

    [EnumMember(Value = "attachments.poll_ids")]
    AttachmentsPollIds,

    [EnumMember(Value = "author_id")]
    AuthorId,

    [EnumMember(Value = "edit_history_tweet_ids")]
    EditHistoryTweetIds,

    [EnumMember(Value = "entities.mentions.username")]
    EntitiesMentionsUsername,

    [EnumMember(Value = "geo.place_id")]
    GeoPlaceId,

    [EnumMember(Value = "in_reply_to_user_id")]
    InReplyToUserId,

    [EnumMember(Value = "entities.note.mentions.username")]
    EntitiesNoteMentionsUsername,

    [EnumMember(Value = "referenced_tweets.id")]
    ReferencedTweetsId,

    [EnumMember(Value = "referenced_tweets.id.author_id")]
    ReferencedTweetsIdAuthorId
}