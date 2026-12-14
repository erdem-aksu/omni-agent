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

namespace OmniAgent.SemanticKernel.OpenAI;

public class OpenAIModelProvider : BaseModelProvider
{
    public override string ProviderId => AgentModelProviderIds.OpenAI;
    public override async Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(endpoint))
            {
                endpoint = endpoint.Trim().TrimEnd('/');

                if (endpoint.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
                {
                    endpoint = endpoint[..^7];
                }
            }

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
                    Endpoint = string.IsNullOrEmpty(endpoint) ? new Uri("https://api.openai.com/v1") : new Uri(endpoint),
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
                            _ when m.Id.Contains("dall-e") => AgentModelType.Image,
                            _ when m.Id.Contains("image") => AgentModelType.Image,
                            _ when m.Id.Contains("sora") => AgentModelType.Video,
                            _ when m.Id.Contains("audio") || m.Id.Contains("tts") || m.Id.Contains("whisper") => AgentModelType.Audio,
                            _ when m.Id.Contains("embedding") => AgentModelType.Embedding,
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