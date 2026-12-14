using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel.Google;

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public class GoogleTextToImagePromptExecutionSettings : PromptExecutionSettings
{
    [JsonPropertyName("aspectRatio")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AspectRatio
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    } = "16:9";

    [JsonPropertyName("negative_prompt")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NegativePrompt
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    public override PromptExecutionSettings Clone()
    {
        return new GoogleTextToImagePromptExecutionSettings
        {
            ModelId = ModelId,
            ExtensionData = ExtensionData,
            AspectRatio = AspectRatio,
            NegativePrompt = NegativePrompt
        };
    }

    public static GoogleTextToImagePromptExecutionSettings FromExecutionSettings(PromptExecutionSettings? executionSettings)
    {
        switch (executionSettings)
        {
            case null:
                return new GoogleTextToImagePromptExecutionSettings();
            case GoogleTextToImagePromptExecutionSettings settings:
                return settings.Clone() as GoogleTextToImagePromptExecutionSettings ?? new GoogleTextToImagePromptExecutionSettings();
            default:
                var json = JsonSerializer.Serialize(executionSettings);
                var googleTextToVideoPromptExecutionSettings = JsonSerializer.Deserialize<GoogleTextToImagePromptExecutionSettings>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );
                return googleTextToVideoPromptExecutionSettings!;
        }
    }
}