using System;
using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace OmniAgent.Agents.Providers.Xai;

public class XaiLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Xai;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint) ?? new Uri("https://api.x.ai/v1");

        builder.AddOpenAIChatCompletion(config.Model!, endpoint, config.ApiKey!, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new OpenAIPromptExecutionSettings
        {
            Temperature = config.Temperature,
            TopP = config.TopP,
            PresencePenalty = config.PresencePenalty,
            FrequencyPenalty = config.FrequencyPenalty,
            MaxTokens = config.MaxOutputTokens,
            ChatSystemPrompt = config.ChatSystemPrompt
        };

        return promptExecutionSettings;
    }
}