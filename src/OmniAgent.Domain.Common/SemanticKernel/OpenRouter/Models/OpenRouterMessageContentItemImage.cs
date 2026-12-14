using System.Text.Json.Serialization;

namespace OmniAgent.SemanticKernel.OpenRouter.Models;

public class OpenRouterMessageContentItemImage
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}