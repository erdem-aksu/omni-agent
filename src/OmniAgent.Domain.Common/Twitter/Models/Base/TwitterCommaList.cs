using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OmniAgent.Twitter.Models.Base;

[JsonConverter(typeof(TwitterCommaListConverter))]
public class TwitterCommaList : List<string>
{
    public TwitterCommaList()
    {
    }

    public TwitterCommaList(params string[] items) : base(items)
    {
    }

    public TwitterCommaList(IEnumerable<string> collection) : base(collection)
    {
    }

    public TwitterCommaList(int capacity) : base(capacity)
    {
    }

    public static implicit operator TwitterCommaList(string? items) => items?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    public static implicit operator TwitterCommaList(string[] items) => new(items);

    public override string ToString()
    {
        return string.Join(",", this.Distinct().Where(x => !string.IsNullOrWhiteSpace(x)));
    }
}

public class TwitterCommaListConverter : JsonConverter<TwitterCommaList>
{
    public override void WriteJson(JsonWriter writer, TwitterCommaList? value, JsonSerializer serializer)
    {
        if (value == null)
        {
            writer.WriteNull();
            return;
        }

        writer.WriteValue(value.ToString());
    }

    public override TwitterCommaList? ReadJson(JsonReader reader, Type objectType, TwitterCommaList? existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        var value = reader.Value?.ToString();

        if (value.IsNullOrWhiteSpace())
        {
            return null;
        }

        var values = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new TwitterCommaList(values);
    }
}