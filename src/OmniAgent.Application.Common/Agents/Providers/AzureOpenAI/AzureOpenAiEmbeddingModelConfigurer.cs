using System.Net.Http;
using Microsoft.SemanticKernel;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.AzureOpenAI;

public class AzureOpenAiEmbeddingModelConfigurer : AgentKernelConfigurerBase, IAgentEmbeddingModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.AzureOpenAI;

    public void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.EmbeddingApiKey, "EmbeddingModelApiKey");

        ValidateApiKey(config.EmbeddingEndpoint, "EmbeddingModelEndpoint");

        builder.AddAzureOpenAIEmbeddingGenerator(deploymentName: null!, endpoint: config.EmbeddingEndpoint!, modelId: config.EmbeddingModel!, apiKey: config.EmbeddingApiKey!, httpClient: httpClient);
    }
}