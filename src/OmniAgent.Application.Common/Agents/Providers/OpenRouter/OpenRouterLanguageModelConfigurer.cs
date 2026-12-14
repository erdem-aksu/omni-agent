using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.OpenRouter;

namespace OmniAgent.Agents.Providers.OpenRouter;

public class OpenRouterLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.OpenRouter;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint);
        builder.AddOpenRouterChatCompletion(config.Model!, config.ApiKey!, endpoint: endpoint, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new OpenRouterPromptExecutionSettings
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