using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OmniAgent.Extensions;

public static class QueryStringExtensions
{
    public static string AddQueryParam(this string original, string name, object? value)
    {
        original += original.Contains('?') ? "&" : "?";

        var path = string.Join(
            "",
            name.Split('.').Select((s, i) => i == 0 ? s : $"[{s}]")
        );
        original += $"{path}={WebUtility.UrlEncode(value?.ToString())}";

        return original;
    }

    public static string AddQueryParam(this string original, IDictionary<string, object?> values)
    {
        foreach (var (key, value) in values)
        {
            original = original.AddQueryParam(key, value);
        }

        return original;
    }

    public static Dictionary<string, string?> ToKeyValueString(this object? metaToken, JsonSerializerSettings? serializerSettings = null, bool isFormData = false)
    {
        var result = new Dictionary<string, string?>();

        if (metaToken == null)
        {
            return result;
        }

        if (metaToken is not JToken token)
        {
            return ToKeyValueString(JObject.FromObject(metaToken, JsonSerializer.CreateDefault(serializerSettings)), serializerSettings, isFormData);
        }

        if (token.HasValues)
        {
            var contentData = new Dictionary<string, string?>();
            foreach (var child in token.Children().ToList())
            {
                var childContent = child.ToKeyValueString(serializerSettings, isFormData);
                contentData = contentData.Concat(childContent)
                    .ToDictionary(k => k.Key, v => v.Value);
            }

            return contentData;
        }

        var jValue = token as JValue;
        if (jValue?.Value == null)
        {
            return result;
        }

        var value = jValue.Type == JTokenType.Date
            ? jValue.ToString("o", CultureInfo.InvariantCulture)
            : jValue.ToString(CultureInfo.InvariantCulture);

        var path = token.Path;

        if (path.Contains("['"))
        {
            path = Regex.Replace(path, @"\[\'(.*?)\'\]", "$1", RegexOptions.Compiled);
        }

        if (isFormData)
        {
            path = string.Join(
                "",
                token.Path.Split('.').Select((s, i) => i == 0 ? s : $"[{s}]")
            );
        }

        return new Dictionary<string, string?> { { path, value } };
    }
}