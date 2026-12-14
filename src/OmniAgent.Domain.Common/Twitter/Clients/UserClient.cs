using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Twitter.Models;
using OmniAgent.Twitter.Models.Base;
using OmniAgent.Twitter.Models.Parameters;

namespace OmniAgent.Twitter.Clients;

public class UserClient
{
    private TwitterClient TwitterClient { get; }

    public UserClient(TwitterClient twitterClient)
    {
        TwitterClient = twitterClient;
    }

    public async Task<BaseResponse<List<User>>> FindUsersById(
        TwitterCommaList ids,
        UserFieldsParameter? userFields = null,
        UserExpansionsParameter? expansions = null,
        TweetFieldsParameter? tweetFields = null
    )
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<User>>>(
            TwitterConstants.Resources.Users,
            options: new { ids, userFields, expansions, tweetFields }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<List<User>>> FindUsersByUsername(
        TwitterCommaList usernames,
        UserFieldsParameter? userFields = null,
        UserExpansionsParameter? expansions = null,
        TweetFieldsParameter? tweetFields = null
    )
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<List<User>>>(
            TwitterConstants.Resources.UsersBy,
            options: new { usernames, userFields, expansions, tweetFields }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<User>> FindUserById(
        string id,
        UserFieldsParameter? userFields = null,
        UserExpansionsParameter? expansions = null,
        TweetFieldsParameter? tweetFields = null
    )
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<User>>(
            TwitterConstants.Resources.UsersById,
            options: new { userFields, expansions, tweetFields },
            urlSegments: new Dictionary<string, string> { { "id", id } }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<User>> FindUserByUsername(
        string username,
        UserFieldsParameter? userFields = null,
        UserExpansionsParameter? expansions = null,
        TweetFieldsParameter? tweetFields = null
    )
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<User>>(
            TwitterConstants.Resources.UsersByUsername,
            options: new { userFields, expansions, tweetFields },
            urlSegments: new Dictionary<string, string> { { "username", username } }
        );

        return response.Data!;
    }

    public async Task<BaseResponse<User>> FindMyUser(
        UserFieldsParameter? userFields = null,
        UserExpansionsParameter? expansions = null,
        TweetFieldsParameter? tweetFields = null
    )
    {
        var response = await TwitterClient.Client.GetAsync<BaseResponse<User>>(
            TwitterConstants.Resources.UsersMe,
            options: new { userFields, expansions, tweetFields }
        );

        return response.Data!;
    }
}