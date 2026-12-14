using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace OmniAgent.SemanticKernel.OpenRouter.Models;

public class OpenRouterResponse
{
    [JsonPropertyName("choices")]
    public List<OpenRouterChoice> Choices { get; set; } = new();

    [JsonPropertyName("usage")]
    public OpenRouterUsage? Usage { get; set; }
}

public class OpenRouterUsage
{
    [JsonPropertyName("total_tokens")]
    public long TotalTokens { get; set; }
}

public class OpenRouterChoice
{
    [JsonPropertyName("message")]
    public OpenRouterMessage Message { get; set; } = new();

    [JsonPropertyName("delta")]
    public OpenRouterMessage? Delta { get; set; }
}