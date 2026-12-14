using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace OmniAgent.Agents.Providers.Generic;

public class OpenAICompatibleLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer, IAgentModelProtocolConfigurer
{
    public string ProviderId => AgentModelProtocolIds.OpenAICompatibleProviderId;

    public string ProtocolKind => AgentModelProtocolIds.OpenAICompatible;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        var endpoint = ResolveEndpoint(config.Endpoint) ?? ResolveEndpoint(config.ProviderDefaultEndpoint);
        httpClient.BaseAddress = endpoint;
        builder.AddOpenAIChatCompletion(config.Model!, config.ApiKey ?? "not-needed", httpClient: httpClient);

        return new OpenAIPromptExecutionSettings
        {
            Temperature = config.Temperature,
            TopP = config.TopP,
            PresencePenalty = config.PresencePenalty,
            FrequencyPenalty = config.FrequencyPenalty,
            MaxTokens = config.MaxOutputTokens,
            ChatSystemPrompt = config.ChatSystemPrompt
        };
    }
}