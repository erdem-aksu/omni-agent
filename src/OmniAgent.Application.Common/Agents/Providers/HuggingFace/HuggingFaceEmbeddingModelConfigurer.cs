using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.HuggingFace;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.HuggingFace;

public class HuggingFaceEmbeddingModelConfigurer : AgentKernelConfigurerBase, IAgentEmbeddingModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.HuggingFace;

    public void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.EmbeddingApiKey, "EmbeddingModelApiKey");

        var endpoint = ResolveEndpoint(config.EmbeddingEndpoint);
        builder.AddHuggingFaceRouterEmbeddingGenerator(config.EmbeddingModel!, endpoint: endpoint, apiKey: config.EmbeddingApiKey!, httpClient: httpClient);
    }
}