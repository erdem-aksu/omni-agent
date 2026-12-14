using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel.Google;

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public class GoogleTextToVideoPromptExecutionSettings : PromptExecutionSettings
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

    [JsonPropertyName("resolution")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Resolution
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    } = "720p";

    [JsonPropertyName("duration")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Duration
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    } = 5;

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

    [JsonPropertyName("use_agent_image_generation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool? UseAgentImageGeneration
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("use_agent_audio_generation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool? UseAgentAudioGeneration
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("image_url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImageUrl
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
        return new GoogleTextToVideoPromptExecutionSettings
        {
            ModelId = ModelId,
            ExtensionData = ExtensionData,
            AspectRatio = AspectRatio,
            Duration = Duration,
            NegativePrompt = NegativePrompt,
            UseAgentImageGeneration = UseAgentImageGeneration,
            UseAgentAudioGeneration = UseAgentAudioGeneration,
            ImageUrl = ImageUrl
        };
    }

    public static GoogleTextToVideoPromptExecutionSettings FromExecutionSettings(PromptExecutionSettings? executionSettings)
    {
        switch (executionSettings)
        {
            case null:
                return new GoogleTextToVideoPromptExecutionSettings();
            case GoogleTextToVideoPromptExecutionSettings settings:
                return settings.Clone() as GoogleTextToVideoPromptExecutionSettings ?? new GoogleTextToVideoPromptExecutionSettings();
            default:
                var json = JsonSerializer.Serialize(executionSettings);
                var googleTextToVideoPromptExecutionSettings = JsonSerializer.Deserialize<GoogleTextToVideoPromptExecutionSettings>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );
                return googleTextToVideoPromptExecutionSettings!;
        }
    }
}