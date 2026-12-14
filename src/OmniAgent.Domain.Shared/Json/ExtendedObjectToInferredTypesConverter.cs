using System;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Volo.Abp.Json.SystemTextJson.JsonConverters;

namespace OmniAgent.Json;

public class ExtendedObjectToInferredTypesConverter : ObjectToInferredTypesConverter
{
    public override object Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.True => true,
        JsonTokenType.False => false,
        JsonTokenType.Number when reader.TryGetInt64(out var l) => l,
        JsonTokenType.Number => reader.GetDouble(),
        JsonTokenType.String when reader.TryGetDateTime(out var datetime) => datetime,
        JsonTokenType.String when TryGetTimeOnly(ref reader, typeToConvert, options, out var timeOnly) => timeOnly!,
        JsonTokenType.String when TryGetDateOnly(ref reader, typeToConvert, options, out var dateOnly) => dateOnly!,
        JsonTokenType.String => reader.GetString()!,
        _ => base.Read(ref reader, typeToConvert, options)
    };

    private bool TryGetTimeOnly(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options, out TimeOnly? timeOnly)
    {
        timeOnly = null;

        try
        {
            var str = reader.GetString();

            if (str is null || str.Length is < 3 or > 96 || str.Split(':', 3).Length != 3)
            {
                return false;
            }

            timeOnly = JsonMetadataServices.TimeOnlyConverter.Read(ref reader, typeToConvert, options);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool TryGetDateOnly(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options, out DateOnly? dateOnly)
    {
        dateOnly = null;

        try
        {
            dateOnly = JsonMetadataServices.DateOnlyConverter.Read(ref reader, typeToConvert, options);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}