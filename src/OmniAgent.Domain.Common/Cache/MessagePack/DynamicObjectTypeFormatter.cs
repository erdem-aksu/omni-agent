using MessagePack;
using MessagePack.Formatters;

namespace OmniAgent.Cache.MessagePack;

public class DynamicObjectTypeFormatter : IMessagePackFormatter<object?>
{
    public static readonly DynamicObjectTypeFormatter Instance = new();

    private const sbyte TypelessTypeCode = 100;

    public void Serialize(ref MessagePackWriter writer, object? value, MessagePackSerializerOptions options)
    {
        DynamicObjectTypeFallbackFormatter.Instance.Serialize(ref writer, value, options);
    }

    public object Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.NextMessagePackType == MessagePackType.Extension)
        {
            var peekReader = reader.CreatePeekReader();

            if (peekReader.ReadExtensionFormatHeader().TypeCode == TypelessTypeCode)
            {
                return TypelessFormatter.Instance.Deserialize(ref reader, options)!;
            }
        }

        return DynamicObjectTypeFallbackFormatter.Instance.Deserialize(ref reader, options)!;
    }
}