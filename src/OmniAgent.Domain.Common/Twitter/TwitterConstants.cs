using System.Text.RegularExpressions;

namespace OmniAgent.Twitter;

public static class TwitterConstants
{
    public const string BaseUrl = "https://api.x.com";

    public const string OAuthPinCodeParam = "oob";

    public static readonly Regex AuthRequestTokenParserRegex = new("oauth_token=(?<oauth_token>[^&]+)&oauth_token_secret=(?<oauth_token_secret>[^&]+)&oauth_callback_confirmed=(?<oauth_callback_confirmed>[^&]+)", RegexOptions.Compiled);
    public static readonly Regex AuthAccessTokenParserRegex = new("oauth_token=(?<oauth_token>[^&]+)&oauth_token_secret=(?<oauth_token_secret>[^&]+)&user_id=(?<user_id>[^&]+)&screen_name=(?<screen_name>[^&]+)", RegexOptions.Compiled);

    public static class Resources
    {
        public const string AuthCreateBearerToken = "/oauth2/token";
        public const string AuthRequestToken = "/oauth/request_token";
        public const string AuthAccessToken = "/oauth/access_token";
        public const string AuthAuthorize = "/oauth/authorize";
        public const string AuthInvalidateBearerToken = "/oauth2/invalidate_token";
        public const string AuthInvalidateAccessToken = "/1.1/oauth/invalidate_token";

        public const string CommunitiesSearch = "/2/communities/search";
        public const string CommunitiesById = "/2/communities/{id}";
        public const string ComplianceJobs = "/2/compliance/jobs";
        public const string ComplianceJobsById = "/2/compliance/jobs/{id}";
        public const string ConnectionsAll = "/2/connections/all";

        public const string DmConversations = "/2/dm_conversations";
        public const string DmConversationsWith = "/2/dm_conversations/with/{participant_id}/dm_events";
        public const string DmConversationsWithMessages = "/2/dm_conversations/with/{participant_id}/messages";
        public const string DmConversationsByIdMessages = "/2/dm_conversations/{dm_conversation_id}/messages";
        public const string DmConversationsByIdDmEvents = "/2/dm_conversations/{id}/dm_events";
        public const string DmEvents = "/2/dm_events";
        public const string DmEventsById = "/2/dm_events/{event_id}";

        public const string Insights28hr = "/2/insights/28hr";
        public const string InsightsHistorical = "/2/insights/historical";

        public const string LikesComplianceStream = "/2/likes/compliance/stream";
        public const string LikesFirehoseStream = "/2/likes/firehose/stream";
        public const string LikesSample10Stream = "/2/likes/sample10/stream";

        public const string Lists = "/2/lists";
        public const string ListsById = "/2/lists/{id}";
        public const string ListsByIdFollowers = "/2/lists/{id}/followers";
        public const string ListsByIdMembers = "/2/lists/{id}/members";
        public const string ListsByIdMembersByUserId = "/2/lists/{id}/members/{user_id}";
        public const string ListsByIdTweets = "/2/lists/{id}/tweets";
        public const string Notes = "/2/notes";

        public const string Spaces = "/2/spaces";
        public const string SpacesByCreatorIds = "/2/spaces/by/creator_ids";
        public const string SpacesSearch = "/2/spaces/search";
        public const string SpacesById = "/2/spaces/{id}";
        public const string SpacesByIdBuyers = "/2/spaces/{id}/buyers";
        public const string SpacesByIdTweets = "/2/spaces/{id}/tweets";

        public const string TrendsByWoeid = "/2/trends/by/woeid/{woeid}";

        public const string Tweets = "/2/tweets";
        public const string TweetsComplianceStream = "/2/tweets/compliance/stream";
        public const string TweetsCountsAll = "/2/tweets/counts/all";
        public const string TweetsCountsRecent = "/2/tweets/counts/recent";
        public const string TweetsFirehoseStream = "/2/tweets/firehose/stream";
        public const string TweetsFirehoseStreamLangEn = "/2/tweets/firehose/stream/lang/en";
        public const string TweetsFirehoseStreamLangJa = "/2/tweets/firehose/stream/lang/ja";
        public const string TweetsFirehoseStreamLangKo = "/2/tweets/firehose/stream/lang/ko";
        public const string TweetsFirehoseStreamLangPt = "/2/tweets/firehose/stream/lang/pt";
        public const string TweetsLabelStream = "/2/tweets/label/stream";
        public const string TweetsSampleStream = "/2/tweets/sample/stream";
        public const string TweetsSample10Stream = "/2/tweets/sample10/stream";
        public const string TweetsSearchAll = "/2/tweets/search/all";
        public const string TweetsSearchRecent = "/2/tweets/search/recent";
        public const string TweetsSearchStream = "/2/tweets/search/stream";
        public const string TweetsSearchStreamRules = "/2/tweets/search/stream/rules";
        public const string TweetsSearchStreamRulesCounts = "/2/tweets/search/stream/rules/counts";
        public const string TweetsById = "/2/tweets/{id}";
        public const string TweetsByIdLikingUsers = "/2/tweets/{id}/liking_users";
        public const string TweetsByIdQuoteTweets = "/2/tweets/{id}/quote_tweets";
        public const string TweetsByIdRetweetedBy = "/2/tweets/{id}/retweeted_by";
        public const string TweetsByIdRetweets = "/2/tweets/{id}/retweets";
        public const string TweetsByTweetIdHidden = "/2/tweets/{tweet_id}/hidden";
        public const string UsageTweets = "/2/usage/tweets";

        public const string Users = "/2/users";
        public const string UsersBy = "/2/users/by";
        public const string UsersByUsername = "/2/users/by/username/{username}";
        public const string UsersComplianceStream = "/2/users/compliance/stream";
        public const string UsersMe = "/2/users/me";
        public const string UsersPersonalizedTrends = "/2/users/personalized_trends";
        public const string UsersRepostsOfMe = "/2/users/reposts_of_me";
        public const string UsersSearch = "/2/users/search";
        public const string UsersById = "/2/users/{id}";
        public const string UsersByIdBlocking = "/2/users/{id}/blocking";
        public const string UsersByIdBookmarks = "/2/users/{id}/bookmarks";
        public const string UsersByIdBookmarksFolders = "/2/users/{id}/bookmarks/folders";
        public const string UsersByIdBookmarksFoldersByFolderId = "/2/users/{id}/bookmarks/folders/{folder_id}";
        public const string UsersByIdBookmarksByTweetId = "/2/users/{id}/bookmarks/{tweet_id}";
        public const string UsersByIdDmBlock = "/2/users/{id}/dm/block";
        public const string UsersByIdDmUnblock = "/2/users/{id}/dm/unblock";
        public const string UsersByIdFollowingLists = "/2/users/{id}/followed_lists";
        public const string UsersByIdFollowingListsByListId = "/2/users/{id}/followed_lists/{list_id}";
        public const string UsersByIdFollowers = "/2/users/{id}/followers";
        public const string UsersByIdFollowing = "/2/users/{id}/following";
        public const string UsersByIdLikedTweets = "/2/users/{id}/liked_tweets";
        public const string UsersByIdLikes = "/2/users/{id}/likes";
        public const string UsersByIdLikesByTweetId = "/2/users/{id}/likes/{tweet_id}";
        public const string UsersByIdListMemberships = "/2/users/{id}/list_memberships";
        public const string UsersByIdMentions = "/2/users/{id}/mentions";
        public const string UsersByIdMuting = "/2/users/{id}/muting";
        public const string UsersByIdOwnedLists = "/2/users/{id}/owned_lists";
        public const string UsersByIdPinnedLists = "/2/users/{id}/pinned_lists";
        public const string UsersByIdPinnedListsByListId = "/2/users/{id}/pinned_lists/{list_id}";
        public const string UsersByIdRetweets = "/2/users/{id}/retweets";
        public const string UsersByIdRetweetsBySourceTweetId = "/2/users/{id}/retweets/{source_tweet_id}";
        public const string UsersByIdTimelinesReverseChronological = "/2/users/{id}/timelines/reverse_chronological";
        public const string UsersByIdTweets = "/2/users/{id}/tweets";
        public const string UsersBySourceUserIdFollowingTargetUserId = "/2/users/{source_user_id}/following/{target_user_id}";
        public const string UsersBySourceUserIdMutingTargetUserId = "/2/users/{source_user_id}/muting/{target_user_id}";

        public const string MediaUpload = "https://upload.twitter.com/1.1/media/upload.json";
    }
}