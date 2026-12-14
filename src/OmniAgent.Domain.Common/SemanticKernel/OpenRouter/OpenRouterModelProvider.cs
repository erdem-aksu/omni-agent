using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;

namespace OmniAgent.SemanticKernel.OpenRouter;

public class OpenRouterModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.OpenRouter;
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

            var baseUri = string.IsNullOrEmpty(endpoint) ? new Uri("https://openrouter.ai") : new Uri(endpoint);
            var modelsUri = new Uri(baseUri, "/api/v1/models");

            using var httpClient = HttpClientFactory.CreateClient("ModelProvider");
            using var request = new HttpRequestMessage(HttpMethod.Get, modelsUri);

            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }

            var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var jsonString = await response.Content.ReadAsStringAsync(cancellationToken);
            var json = JObject.Parse(jsonString);

            if (json["data"] is not JArray dataArray)
            {
                return [];
            }

            var modelsInfo = dataArray
                .Select(ParseModelInfo)
                .Where(c => c != null)
                .Cast<ModelInfo>()
                .ToList();

            await SetCacheAsync(modelsInfo, endpoint, cancellationToken);

            return modelsInfo;
        }
        catch
        {
            return [];
        }
    }

    private ModelInfo? ParseModelInfo(JToken model)
    {
        var id = model["id"]?.ToString() ?? model["name"]?.ToString();
        var name = model["name"]?.ToString() ?? id;
        var architecture = model["architecture"];

        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || architecture == null)
        {
            return null;
        }

        var inputModalities = architecture["input_modalities"]?.ToObject<List<string>>() ?? [];
        var outputModalities = architecture["output_modalities"]?.ToObject<List<string>>() ?? [];

        AgentModelType? modelType = null;
        if (inputModalities.Contains("text") && outputModalities.Contains("image"))
        {
            modelType = AgentModelType.Image;
        }

        if (inputModalities.Contains("text") && outputModalities.Contains("embedding"))
        {
            modelType = AgentModelType.Embedding;
        }
        else if (inputModalities.Contains("text") && outputModalities.Contains("text"))
        {
            modelType = AgentModelType.Text;
        }

        if (modelType == null)
        {
            return null;
        }

        return new ModelInfo(id, name, modelType.Value);
    }
}