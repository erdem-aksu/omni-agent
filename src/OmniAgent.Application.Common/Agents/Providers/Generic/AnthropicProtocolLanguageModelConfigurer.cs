using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.Anthropic;

namespace OmniAgent.Agents.Providers.Generic;

public class AnthropicProtocolLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer, IAgentModelProtocolConfigurer
{
    public string ProviderId => AgentModelProtocolIds.AnthropicProviderId;

    public string ProtocolKind => AgentModelProtocolIds.Anthropic;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint) ?? ResolveEndpoint(config.ProviderDefaultEndpoint);

        builder.AddAnthropicChatCompletion(config.Model!, config.ApiKey!, endpoint: endpoint, httpClient: httpClient);

        return new AnthropicPromptExecutionSettings
        {
            Temperature = (decimal?) config.Temperature,
            TopP = (decimal?) config.TopP,
            MaxTokens = config.MaxOutputTokens,
            ChatSystemPrompt = config.ChatSystemPrompt
        };
    }
}