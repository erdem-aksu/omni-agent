using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.MistralAI;

namespace OmniAgent.Agents.Providers.Mistral;

public class MistralLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Mistral;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint);
        builder.AddMistralChatCompletion(config.Model!, config.ApiKey!, endpoint: endpoint, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new MistralAIPromptExecutionSettings
        {
            Temperature = config.Temperature,
            TopP = config.TopP,
            MaxTokens = config.MaxOutputTokens,
            PresencePenalty = config.PresencePenalty,
            FrequencyPenalty = config.FrequencyPenalty
        };

        return promptExecutionSettings;
    }
}