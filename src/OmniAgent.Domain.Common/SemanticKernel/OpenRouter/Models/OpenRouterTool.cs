using System.Text.Json.Serialization;

namespace OmniAgent.SemanticKernel.OpenRouter.Models;

public class OpenRouterTool
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "function";

    [JsonPropertyName("function")]
    public OpenRouterFunctionDescription Function { get; set; } = new();
}