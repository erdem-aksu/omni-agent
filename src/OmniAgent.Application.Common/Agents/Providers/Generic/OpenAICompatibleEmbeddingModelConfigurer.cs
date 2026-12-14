using System.Net.Http;
using Microsoft.SemanticKernel;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Generic;

public class OpenAICompatibleEmbeddingModelConfigurer : AgentKernelConfigurerBase, IAgentEmbeddingModelConfigurer, IAgentModelProtocolConfigurer
{
    public string ProviderId => AgentModelProtocolIds.OpenAICompatibleProviderId;

    public string ProtocolKind => AgentModelProtocolIds.OpenAICompatible;

    public void Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        httpClient.BaseAddress = ResolveEndpoint(config.EmbeddingEndpoint) ?? ResolveEndpoint(config.ProviderDefaultEndpoint);

        builder.AddOpenAIEmbeddingGenerator(config.EmbeddingModel!, config.EmbeddingApiKey ?? "not-needed", httpClient: httpClient);
    }
}