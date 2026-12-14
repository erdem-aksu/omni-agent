using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel.Anthropic;

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public class AnthropicPromptExecutionSettings : PromptExecutionSettings
{
    [JsonPropertyName("temperature")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Temperature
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
    public decimal? TopP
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

    [JsonPropertyName("stop_sequences")]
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

    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IDictionary<string, string>? Metadata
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

        if (StopSequences is not null)
        {
            StopSequences = new ReadOnlyCollection<string>(StopSequences);
        }

        if (Metadata is not null)
        {
            Metadata = new ReadOnlyDictionary<string, string>(Metadata);
        }

        base.Freeze();
    }

    public override PromptExecutionSettings Clone()
    {
        return new AnthropicPromptExecutionSettings
        {
            ModelId = ModelId,
            ExtensionData = ExtensionData is not null ? new Dictionary<string, object>(ExtensionData) : null,
            Temperature = Temperature,
            TopP = TopP,
            MaxTokens = MaxTokens,
            StopSequences = StopSequences is not null ? new List<string>(StopSequences) : null,
            ChatSystemPrompt = ChatSystemPrompt,
            FunctionChoiceBehavior = FunctionChoiceBehavior,
            Metadata = Metadata is not null ? new Dictionary<string, string>(Metadata) : null
        };
    }

    public static AnthropicPromptExecutionSettings FromExecutionSettings(PromptExecutionSettings? executionSettings)
    {
        switch (executionSettings)
        {
            case null:
                return new AnthropicPromptExecutionSettings();
            case AnthropicPromptExecutionSettings settings:
                return settings;
        }

        var json = JsonSerializer.Serialize(executionSettings);

        var anthropicExecutionSettings = JsonSerializer.Deserialize<AnthropicPromptExecutionSettings>(
            json,
            new JsonSerializerOptions
            {
                AllowTrailingCommas = true,
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip
            }
        );

        anthropicExecutionSettings!.FunctionChoiceBehavior = executionSettings.FunctionChoiceBehavior;

        return anthropicExecutionSettings;
    }
}