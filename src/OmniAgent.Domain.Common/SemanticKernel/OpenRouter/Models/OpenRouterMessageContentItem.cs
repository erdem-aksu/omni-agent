using System.Text.Json.Serialization;

namespace OmniAgent.SemanticKernel.OpenRouter.Models;

public class OpenRouterMessageContentItem
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = null!;

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("image_url")]
    public OpenRouterMessageContentItemImage? ImageUrl { get; set; }
}