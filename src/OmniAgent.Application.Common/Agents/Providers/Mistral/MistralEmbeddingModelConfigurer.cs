using System.Net.Http;
using Microsoft.SemanticKernel;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Mistral;

public class MistralEmbeddingModelConfigurer : AgentKernelConfigurerBase, IAgentEmbeddingModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Mistral;

    public void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.EmbeddingApiKey, "EmbeddingModelApiKey");

        var endpoint = ResolveEndpoint(config.EmbeddingEndpoint);
        builder.AddMistralEmbeddingGenerator(config.EmbeddingModel!, config.EmbeddingApiKey!, endpoint: endpoint, httpClient: httpClient);
    }
}