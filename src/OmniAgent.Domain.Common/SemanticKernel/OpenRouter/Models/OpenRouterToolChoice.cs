using System.Text.Json.Serialization;

namespace OmniAgent.SemanticKernel.OpenRouter.Models;

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public class OpenRouterToolChoice
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "function";

    [JsonPropertyName("name")]
    public string Name { get; set; } = null!;
}