using System.Net.Http;
using Microsoft.SemanticKernel;
using Volo.Abp;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Ollama;

public class OllamaEmbeddingModelConfigurer : AgentKernelConfigurerBase, IAgentEmbeddingModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Ollama;

    public void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        var endpoint = ResolveEndpoint(config.EmbeddingEndpoint);
        if (endpoint == null)
        {
            throw new UserFriendlyException(L["Validation:Required", L["EmbeddingModelEndpoint"]]);
        }

        httpClient.BaseAddress = endpoint;
        builder.AddOllamaEmbeddingGenerator(config.EmbeddingModel!, httpClient: httpClient);
    }
}