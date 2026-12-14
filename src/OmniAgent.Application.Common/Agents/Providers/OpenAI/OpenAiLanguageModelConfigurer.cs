using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace OmniAgent.Agents.Providers.OpenAI;

public class OpenAiLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.OpenAI;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint);
        httpClient.BaseAddress = endpoint;
        builder.AddOpenAIChatCompletion(config.Model!, config.ApiKey!, httpClient: httpClient);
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