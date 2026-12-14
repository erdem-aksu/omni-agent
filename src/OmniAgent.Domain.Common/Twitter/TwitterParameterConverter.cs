using System;
using System.Linq;
using Newtonsoft.Json;
using OmniAgent.Extensions;
using OmniAgent.Twitter.Models.Base;

namespace OmniAgent.Twitter;

public class TwitterParameterConverter<TEnum> : JsonConverter<TwitterParemeter<TEnum>> where TEnum : Enum
{
    public override void WriteJson(JsonWriter writer, TwitterParemeter<TEnum>? value, JsonSerializer serializer)
    {
        if (value == null || value.Count == 0)
        {
            writer.WriteNull();
            return;
        }

        writer.WriteValue(string.Join(",", value.Select(x => x.GetStringValue()).Distinct()));
    }

    public override TwitterParemeter<TEnum>? ReadJson(JsonReader reader, Type objectType, TwitterParemeter<TEnum>? existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
        {
            return null!;
        }

        if (reader.TokenType == JsonToken.String && objectType.BaseType?.IsGenericType == true && objectType.BaseType.GetGenericTypeDefinition() == typeof(TwitterParemeter<>))
        {
            var enumType = objectType.BaseType.GetGenericArguments().FirstOrDefault();

            if (enumType is not { IsEnum: true })
            {
                throw new JsonSerializationException($"Unexpected type {objectType} when parsing fields parameter.");
            }

            var value = reader.Value?.ToString();
            if (string.IsNullOrWhiteSpace(value))
            {
                return Activator.CreateInstance(objectType) as TwitterParemeter<TEnum>;
            }

            var fields = value.Split(",").Distinct().Select(x => Enum.TryParse(enumType, x, out var result) ? result : null).Where(x => x != null).ToArray();
            return Activator.CreateInstance(objectType, fields) as TwitterParemeter<TEnum>;
        }

        throw new JsonSerializationException($"Unexpected token {reader.TokenType} when parsing fields parameter.");
    }
}