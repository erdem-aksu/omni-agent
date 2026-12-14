using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OmniAgent.Json;

public class DBNullJsonConverter : JsonConverter<DBNull>
{
    public override DBNull Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return DBNull.Value;
    }

    public override void Write(Utf8JsonWriter writer, DBNull value, JsonSerializerOptions options)
    {
        writer.WriteNullValue();
    }
}