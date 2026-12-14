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

namespace OmniAgent.SemanticKernel.Mistral;

public class MistralModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.Mistral;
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

            if (string.IsNullOrEmpty(apiKey))
            {
                return [];
            }

            var baseUri = string.IsNullOrEmpty(endpoint) ? new Uri("https://api.mistral.ai") : new Uri(endpoint);
            var modelsUri = new Uri(baseUri, "/v1/models");

            using var httpClient = HttpClientFactory.CreateClient("ModelProvider");
            using var request = new HttpRequestMessage(HttpMethod.Get, modelsUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var jsonString = await response.Content.ReadAsStringAsync(cancellationToken);
            var json = JObject.Parse(jsonString);

            if (json["data"] is not JArray modelsArray)
            {
                return [];
            }

            var modelsInfo = modelsArray
                .Select(ParseModelInfo)
                .Where(m => m != null)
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

    private ModelInfo? ParseModelInfo(JToken modelToken)
    {
        var id = modelToken["id"]?.ToString();
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        var capabilities = modelToken["capabilities"];
        if (capabilities == null)
        {
            return null;
        }

        var modelTypes = new List<AgentModelType>();

        if (capabilities["completion_chat"]?.Value<bool>() == true ||
            capabilities["completion_fim"]?.Value<bool>() == true ||
            capabilities["function_calling"]?.Value<bool>() == true ||
            capabilities["classification"]?.Value<bool>() == true)
        {
            modelTypes.Add(AgentModelType.Text);
        }

        if (capabilities["vision"]?.Value<bool>() == true)
        {
            modelTypes.Add(AgentModelType.Image);
        }

        if (id.Contains("embed"))
        {
            modelTypes.Add(AgentModelType.Embedding);
        }

        var primaryType = modelTypes.FirstOrDefault();
        if (modelTypes.Count == 0)
        {
            primaryType = AgentModelType.Text;
        }

        return new ModelInfo(id, id, primaryType);
    }
}