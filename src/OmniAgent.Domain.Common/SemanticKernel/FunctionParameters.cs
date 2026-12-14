using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.SemanticKernel;

namespace OmniAgent.SemanticKernel;

public sealed class FunctionParameters
{
    private static readonly JsonElement s_defaultParameterSchema = JsonDocument.Parse("{}").RootElement;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "object";

    [JsonPropertyName("required")]
    public List<string> Required { get; set; } = [];

    [JsonPropertyName("properties")]
    public Dictionary<string, JsonElement> Properties { get; set; } = new();

    public static JsonNode CreateSchema(KernelFunction functions)
    {
        var functionParameters = new FunctionParameters();

        foreach (var parameterMetadata in functions.Metadata.Parameters)
        {
            functionParameters.Properties.Add(parameterMetadata.Name, parameterMetadata.Schema is not { } schema ? s_defaultParameterSchema : schema.RootElement);

            if (parameterMetadata.IsRequired)
            {
                functionParameters.Required.Add(parameterMetadata.Name);
            }
        }

        return JsonSerializer.SerializeToNode(functionParameters)!;
    }
}