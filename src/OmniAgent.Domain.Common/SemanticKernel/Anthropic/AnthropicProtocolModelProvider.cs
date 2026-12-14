using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Anthropic.SDK;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;

namespace OmniAgent.SemanticKernel.Anthropic;

public class AnthropicProtocolModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProtocolIds.AnthropicProviderId;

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

            var client = new AnthropicClient(new APIAuthentication(apiKey), HttpClientFactory.CreateClient("ModelProvider"));

            if (!string.IsNullOrWhiteSpace(endpoint))
            {
                client.ApiUrlFormat = endpoint.Contains("{0}")
                    ? endpoint
                    : $"{endpoint.TrimEnd('/')}/{{0}}/{{1}}";
            }

            var modelList = await client.Models.ListModelsAsync(limit: 100, ctx: cancellationToken);

            if (modelList.Models == null || modelList.Models.Count == 0)
            {
                return [];
            }

            var modelInfos = modelList.Models
                .Select(m => new ModelInfo(m.Id, m.DisplayName ?? m.Id, AgentModelType.Text))
                .ToList();

            await SetCacheAsync(modelInfos, endpoint, cancellationToken);

            return modelInfos;
        }
        catch
        {
            return [];
        }
    }
}