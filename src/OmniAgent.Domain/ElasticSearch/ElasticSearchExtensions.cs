using System.Collections.Generic;
using System.Text.Json;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Search;

namespace OmniAgent.ElasticSearch;

public static class ElasticSearchExtensions
{
    public static IReadOnlyCollection<TDocument> GetDocumentsOrDefault<TDocument>(this SearchResponse<TDocument> response)
        where TDocument : class
    {
        return response.IsSuccess() ? response.Documents : new List<TDocument>();
    }

    public static IReadOnlyCollection<Hit<TDocument>> GetHitsOrDefault<TDocument>(this SearchResponse<TDocument> response)
        where TDocument : class
    {
        return response.IsSuccess() ? response.Hits : new List<Hit<TDocument>>();
    }

    public static IReadOnlyCollection<TDocument> GetDocumentsOrDefault<TDocument>(this ScrollResponse<TDocument> response)
        where TDocument : class
    {
        return response.IsSuccess() ? response.Documents : new List<TDocument>();
    }

    public static IReadOnlyCollection<Hit<TDocument>> GetHitsOrDefault<TDocument>(this ScrollResponse<TDocument> response)
        where TDocument : class
    {
        return response.IsSuccess() ? response.Hits : new List<Hit<TDocument>>();
    }

    public static TValue? GetFieldValue<TDocument, TValue>(
        this Hit<TDocument> hit,
        string fieldName,
        string? innerFieldName = null,
        TValue? defaultValue = default)
        where TDocument : class
    {
        var value = hit.Fields?.GetValueOrDefault(fieldName);

        if (value is not JsonElement { ValueKind: JsonValueKind.Array } jsonElement)
        {
            return defaultValue;
        }

        var innerValue = jsonElement[0];

        if (innerFieldName != null)
        {
            innerValue = innerValue.GetProperty(innerFieldName);
        }

        if (innerValue.ValueKind == JsonValueKind.Array)
        {
            innerValue = innerValue[0];
        }

        return JsonSerializer.Deserialize<TValue>(innerValue.GetRawText());
    }

    public static IReadOnlyList<TValue> GetFieldValues<TDocument, TValue>(
        this Hit<TDocument> hit,
        string fieldName,
        string? innerFieldName = null)
        where TDocument : class
    {
        var value = hit.Fields?.GetValueOrDefault(fieldName);

        var list = new List<TValue>();

        if (value is not JsonElement { ValueKind: JsonValueKind.Array } jsonElement)
        {
            return list;
        }

        foreach (var element in jsonElement.EnumerateArray())
        {
            var innerValue = element;

            if (innerFieldName != null)
            {
                innerValue = innerValue.GetProperty(innerFieldName);
            }

            if (innerValue.ValueKind == JsonValueKind.Array)
            {
                innerValue = innerValue[0];
            }

            var item = JsonSerializer.Deserialize<TValue>(innerValue.GetRawText());

            if (item != null)
            {
                list.Add(item);
            }
        }

        return list;
    }
}