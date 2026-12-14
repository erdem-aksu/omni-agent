using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.Google;

namespace OmniAgent.Agents.Providers.Google;

public class GoogleLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Google;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        builder.AddGoogleAIGeminiChatCompletion(config.Model!, config.ApiKey!, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new GeminiPromptExecutionSettings
        {
            Temperature = config.Temperature,
            TopP = config.TopP,
            MaxTokens = config.MaxOutputTokens
        };

        return promptExecutionSettings;
    }
}