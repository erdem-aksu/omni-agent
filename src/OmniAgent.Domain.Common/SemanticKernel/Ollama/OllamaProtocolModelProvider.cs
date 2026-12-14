using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;

namespace OmniAgent.SemanticKernel.Ollama;

public class OllamaProtocolModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProtocolIds.OllamaProviderId;

    public override async Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var cachedData = await GetCacheAsync(endpoint, cancellationToken);

            if (cachedData != null)
            {
                return cachedData;
            }

            if (string.IsNullOrWhiteSpace(endpoint))
            {
                return [];
            }

            var httpClient = HttpClientFactory.CreateClient("ModelProvider");
            using var response = await httpClient.GetAsync($"{endpoint.TrimEnd('/')}/api/tags", cancellationToken);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(json);

            if (!document.RootElement.TryGetProperty("models", out var modelsElement)
                || modelsElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var modelInfos = new List<ModelInfo>();

            foreach (var modelElement in modelsElement.EnumerateArray())
            {
                if (!modelElement.TryGetProperty("name", out var nameElement)
                    || nameElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var name = nameElement.GetString()!;

                modelInfos.Add(new ModelInfo(
                    name,
                    name,
                    IsEmbeddingModel(name) ? AgentModelType.Embedding : AgentModelType.Text
                ));
            }

            await SetCacheAsync(modelInfos, endpoint, cancellationToken);

            return modelInfos;
        }
        catch
        {
            return [];
        }
    }

    private static bool IsEmbeddingModel(string modelName) =>
        modelName.Contains("embed", StringComparison.OrdinalIgnoreCase)
        || modelName.Contains("nomic", StringComparison.OrdinalIgnoreCase)
        || modelName.Contains("mxbai", StringComparison.OrdinalIgnoreCase)
        || modelName.Contains("bge", StringComparison.OrdinalIgnoreCase);
}