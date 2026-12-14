using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using RestSharp;
using RestSharp.Serializers;

namespace OmniAgent.Twitter;

public class TwitterNewtonsoftJsonSerializer : IRestSerializer, ISerializer, IDeserializer
{
    public static readonly TwitterNewtonsoftJsonContractResolver ContractResolver = new();

    public static readonly JsonSerializerSettings JsonSerializerSettings = new()
    {
        NullValueHandling = NullValueHandling.Ignore,
        MissingMemberHandling = MissingMemberHandling.Ignore,
        ContractResolver = ContractResolver,
        Converters = { new StringEnumConverter() }
    };

    public string? Serialize(object? obj)
    {
        return obj == null ? null : JsonConvert.SerializeObject(obj, JsonSerializerSettings);
    }

    public string? Serialize(Parameter parameter) => Serialize(parameter.Value);

    public T? Deserialize<T>(RestResponse response)
    {
        return JsonConvert.DeserializeObject<T>(response.Content!, JsonSerializerSettings);
    }

    public ISerializer Serializer => this;

    public IDeserializer Deserializer => this;

    public string[] AcceptedContentTypes => ContentType.JsonAccept;

    public ContentType ContentType { get; set; } = ContentType.Json;

    public SupportsContentType SupportsContentType => contentType => contentType.Value.Contains("json", StringComparison.InvariantCultureIgnoreCase);

    public DataFormat DataFormat => DataFormat.Json;
}