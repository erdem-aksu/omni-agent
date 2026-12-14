using System.Net.Http;
using Microsoft.SemanticKernel;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.OpenAI;

public class OpenAiEmbeddingModelConfigurer : AgentKernelConfigurerBase, IAgentEmbeddingModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.OpenAI;

    public void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.EmbeddingApiKey, "EmbeddingModelApiKey");

        httpClient.BaseAddress = ResolveEndpoint(config.EmbeddingEndpoint);

        builder.AddOpenAIEmbeddingGenerator(config.EmbeddingModel!, config.EmbeddingApiKey!, httpClient: httpClient);
    }
}