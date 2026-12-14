using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;

namespace OmniAgent.Agents.Providers.AzureOpenAI;

public class AzureOpenAiLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.AzureOpenAI;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        ValidateApiKey(config.Endpoint, "TextModelEndpoint");

        builder.AddAzureOpenAIChatCompletion(deploymentName: null!, endpoint: config.Endpoint!, modelId: config.Model!, apiKey: config.ApiKey!, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new AzureOpenAIPromptExecutionSettings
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