using Volo.Abp.Data;

namespace OmniAgent.Agents;

public class LibraryAutomationModelConfig : IHasExtraProperties
{
    public string? Type { get; set; }

    public string? Model { get; set; }

    public int MaxInputTokens { get; set; }

    public int MaxOutputTokens { get; set; }

    public string? ChatSystemPrompt { get; set; }

    public double Temperature { get; set; }

    public double TopP { get; set; }

    public double FrequencyPenalty { get; set; }

    public double PresencePenalty { get; set; }

    public string? ImageType { get; set; }

    public string? ImageModel { get; set; }

    public string? VideoType { get; set; }

    public string? VideoModel { get; set; }

    public string? AudioType { get; set; }

    public string? AudioModel { get; set; }

    public string? EmbeddingType { get; set; }

    public string? EmbeddingModel { get; set; }

    public int EmbeddingDimension { get; set; }

    public ExtraPropertyDictionary ExtraProperties { get; protected set; }

    public LibraryAutomationModelConfig()
    {
        ExtraProperties = new ExtraPropertyDictionary();
        this.SetDefaultsForExtraProperties();
    }
}