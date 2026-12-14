using System;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.SemanticKernel.ModelProvider;
using OpenAI;

namespace OmniAgent.SemanticKernel.Xai;

public class XaiModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.Xai;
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

            var httpClient = HttpClientFactory.CreateClient("ModelProvider");
            var client = new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions
                {
                    Endpoint = string.IsNullOrEmpty(endpoint) ? new Uri("https://api.x.ai/v1") : new Uri(endpoint),
                    Transport = new HttpClientPipelineTransport(httpClient),
                    RetryPolicy = new ClientRetryPolicy(0),
                    NetworkTimeout = Timeout.InfiniteTimeSpan
                }
            );
            var models = (await client.GetOpenAIModelClient().GetModelsAsync(cancellationToken)).Value;

            if (models == null || models.Count == 0)
            {
                return [];
            }

            var modelInfos = models
                .Select(
                    m => new ModelInfo(
                        m.Id,
                        m.Id,
                        m.Id switch
                        {
                            _ when m.Id.Contains("image") => AgentModelType.Image,
                            _ => AgentModelType.Text
                        }
                    )
                )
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