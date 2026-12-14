using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel.OpenRouter;

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public class OpenRouterPromptExecutionSettings : PromptExecutionSettings
{
    [JsonPropertyName("temperature")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Temperature
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("top_k")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TopK
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("top_p")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? TopP
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("frequency_penalty")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? FrequencyPenalty
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("presence_penalty")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PresencePenalty
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("max_tokens")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxTokens
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("stop")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IList<string>? StopSequences
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    [JsonPropertyName("system")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChatSystemPrompt
    {
        get;
        set
        {
            ThrowIfFrozen();
            field = value;
        }
    }

    public override void Freeze()
    {
        if (IsFrozen)
        {
            return;
        }

        base.Freeze();

        if (StopSequences != null)
        {
            StopSequences = new ReadOnlyCollection<string>(StopSequences);
        }
    }

    public override PromptExecutionSettings Clone()
    {
        return new OpenRouterPromptExecutionSettings
        {
            ModelId = ModelId,
            ExtensionData = ExtensionData,
            Temperature = Temperature,
            TopP = TopP,
            MaxTokens = MaxTokens,
            StopSequences = StopSequences != null ? new List<string>(StopSequences) : null,
            FunctionChoiceBehavior = FunctionChoiceBehavior,
            TopK = TopK,
            FrequencyPenalty = FrequencyPenalty,
            PresencePenalty = PresencePenalty,
            ChatSystemPrompt = ChatSystemPrompt
        };
    }

    public static OpenRouterPromptExecutionSettings FromExecutionSettings(PromptExecutionSettings? executionSettings)
    {
        switch (executionSettings)
        {
            case null:
                return new OpenRouterPromptExecutionSettings();
            case OpenRouterPromptExecutionSettings settings:
                return settings;
        }

        var json = JsonSerializer.Serialize(executionSettings);

        var openRouterPromptExecutionSettings = JsonSerializer.Deserialize<OpenRouterPromptExecutionSettings>(
            json,
            new JsonSerializerOptions
            {
                AllowTrailingCommas = true,
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip
            }
        );

        openRouterPromptExecutionSettings!.FunctionChoiceBehavior = executionSettings.FunctionChoiceBehavior;

        return openRouterPromptExecutionSettings;
    }
}