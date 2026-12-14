using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.Ollama;
using Volo.Abp;

namespace OmniAgent.Agents.Providers.Generic;

public class OllamaProtocolLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer, IAgentModelProtocolConfigurer
{
    public string ProviderId => AgentModelProtocolIds.OllamaProviderId;

    public string ProtocolKind => AgentModelProtocolIds.Ollama;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        var endpoint = ResolveEndpoint(config.Endpoint) ?? ResolveEndpoint(config.ProviderDefaultEndpoint);

        if (endpoint == null)
        {
            throw new UserFriendlyException(L["Validation:Required", L["TextModelEndpoint"]]);
        }

        httpClient.BaseAddress = endpoint;
        builder.AddOllamaChatCompletion(config.Model!, httpClient: httpClient);

        return new OllamaPromptExecutionSettings
        {
            TopP = (float?) config.TopP,
            Temperature = (float?) config.Temperature
        };
    }
}