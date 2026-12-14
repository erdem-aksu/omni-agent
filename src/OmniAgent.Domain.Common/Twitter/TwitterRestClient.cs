using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using OmniAgent.Extensions;
using OmniAgent.Twitter.Exceptions;
using OmniAgent.Twitter.Models.Base;
using RestSharp;
using RestSharp.Authenticators;
using RestSharp.Serializers;

namespace OmniAgent.Twitter;

public sealed class TwitterRestClient : RestClient
{
    private static readonly Dictionary<string, string> RequestHeaders = new()
    {
        { "Accept", "application/json" }
    };

    public TwitterRestClient(HttpClient httpClient, IAuthenticator? authenticator = null)
        : base(
            httpClient,
            disposeHttpClient: false,
            options => ConfigureClient(options, authenticator),
            ConfigureSerialization
        )
    {
        this.AddDefaultHeaders(RequestHeaders);
    }

    private static void ConfigureSerialization(SerializerConfig config)
    {
        config.UseSerializer<TwitterNewtonsoftJsonSerializer>();
    }

    private static void ConfigureClient(RestClientOptions options, IAuthenticator? authenticator)
    {
        options.BaseUrl = new Uri(TwitterConstants.BaseUrl);
        options.Timeout = TimeSpan.FromMinutes(5);
        options.Authenticator = authenticator;
    }

    public async Task<RestResponse<T>> GetAsync<T>(
        string requestUri,
        object? options = null,
        IDictionary<string, string>? urlSegments = null,
        IDictionary<string, string>? headers = null)
    where T : class, new()
    {
        var request = new RestRequest(requestUri);

        SetParams(request, urlSegments: urlSegments, options: options, headers: headers);

        return await SendAsync<T>(request);
    }

    public async Task<RestResponse<T>> DeleteAsync<T>(
        string requestUri,
        IDictionary<string, string>? urlSegments = null,
        object? options = null,
        IDictionary<string, string>? headers = null)
    where T : class, new()
    {
        var request = new RestRequest(requestUri, Method.Delete);

        SetParams(request, urlSegments: urlSegments, options: options, headers: headers);

        return await SendAsync<T>(request);
    }

    public async Task<RestResponse<T>> PostAsync<T>(
        string requestUri,
        object? value = null,
        IDictionary<string, string>? urlSegments = null,
        bool isJson = true,
        object? options = null,
        IDictionary<string, string>? headers = null)
    where T : class, new()
    {
        var request = new RestRequest(requestUri, Method.Post);

        SetParams(request, value, urlSegments, isJson, options, headers);

        return await SendAsync<T>(request);
    }

    public async Task<RestResponse<T>> PutAsync<T>(
        string requestUri,
        object? value = null,
        IDictionary<string, string>? urlSegments = null,
        bool isJson = true,
        object? options = null,
        IDictionary<string, string>? headers = null)
    where T : class, new()
    {
        var request = new RestRequest(requestUri, Method.Put);

        SetParams(request, value, urlSegments, isJson, options, headers);

        return await SendAsync<T>(request);
    }

    public async Task<RestResponse<T>> PatchAsync<T>(
        string requestUri,
        object? value = null,
        IDictionary<string, string>? urlSegments = null,
        bool isJson = true,
        object? options = null,
        IDictionary<string, string>? headers = null)
    where T : class, new()
    {
        var request = new RestRequest(requestUri, Method.Patch);

        SetParams(request, value, urlSegments, isJson, options, headers);

        return await SendAsync<T>(request);
    }

    public static void SetParams(
        RestRequest request,
        object? value = null,
        IDictionary<string, string>? urlSegments = null,
        bool isJson = true,
        object? options = null,
        IDictionary<string, string>? headers = null)
    {
        AddBody(request, value, isJson);
        AddUrlSegments(request, urlSegments);
        AddQueryParameters(request, options);
        AddHeaders(request, headers);
    }

    private static void AddBody(RestRequest request, object? value, bool isJson = true)
    {
        if (value == null)
        {
            return;
        }

        if (isJson)
        {
            request.AddJsonBody(value);
        }
        else
        {
            request.AlwaysMultipartFormData = true;

            foreach (var pair in value.ToKeyValueString(TwitterNewtonsoftJsonSerializer.JsonSerializerSettings))
            {
                if (pair.Value == null)
                {
                    continue;
                }

                request.AddParameter(pair.Key, pair.Value);
            }
        }
    }

    private static void AddUrlSegments(RestRequest request, IDictionary<string, string>? urlSegments)
    {
        if (urlSegments == null)
        {
            return;
        }

        foreach (var pair in urlSegments)
        {
            request.AddUrlSegment(pair.Key, pair.Value, false);
        }
    }

    private static void AddQueryParameters(RestRequest request, object? options)
    {
        if (options == null)
        {
            return;
        }

        foreach (var pair in options.ToKeyValueString(TwitterNewtonsoftJsonSerializer.JsonSerializerSettings))
        {
            if (pair.Value != null)
            {
                request.AddQueryParameter(pair.Key, pair.Value);
            }
        }
    }

    private static void AddHeaders(RestRequest request, IDictionary<string, string>? headers)
    {
        if (headers == null)
        {
            return;
        }

        request.AddHeaders(headers);
    }

    public async Task<RestResponse<T>> SendAsync<T>(RestRequest request)
    where T : class, new()
    {
        var response = await this.ExecuteAsync<T>(request);

        if (!response.IsSuccessful)
        {
            throw CreateException(request, response);
        }

        return response;
    }

    private TwitterClientException CreateException(RestRequest request, RestResponse response)
    {
        var errorMessage = response.ErrorMessage ?? "An error occurred while processing the request.";

        try
        {
            var apiError = Serializers.GetSerializer(DataFormat.Json)
                .Deserializer
                .Deserialize<ProblemResponse>(response)
                ?.Detail;
            if (!string.IsNullOrWhiteSpace(apiError))
            {
                errorMessage = apiError;
            }
        }
        catch
        {
            // ignored
        }

        var exception = new TwitterClientException(errorMessage, response.ErrorException)
        {
            HttpStatusCode = (int) response.StatusCode,
            RequestUrl = response.ResponseUri?.ToString() ?? request.Resource,
            ApiErrorMsg = errorMessage
        };

        var limitHeader = response.GetHeaderValue("x-rate-limit-limit");
        var remainingHeader = response.GetHeaderValue("x-rate-limit-remaining");
        var resetHeader = response.GetHeaderValue("x-rate-limit-reset");

        if (limitHeader != null && int.TryParse(limitHeader, out var limit))
        {
            exception.RateLimitLimit = limit;
        }

        if (remainingHeader != null && int.TryParse(remainingHeader, out var remaining))
        {
            exception.RateLimitRemaining = remaining;
        }

        if (resetHeader != null && long.TryParse(resetHeader, out var reset))
        {
            exception.RateLimitReset = DateTimeOffset.FromUnixTimeSeconds(reset).DateTime;
        }

        return exception;
    }
}