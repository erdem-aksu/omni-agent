using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.Anthropic;

namespace OmniAgent.Agents.Providers.Anthropic;

public class AnthropicLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Anthropic;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint);

        builder.AddAnthropicChatCompletion(config.Model!, config.ApiKey!, endpoint: endpoint, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new AnthropicPromptExecutionSettings
        {
            Temperature = (decimal?) config.Temperature,
            TopP = (decimal?) config.TopP,
            MaxTokens = config.MaxOutputTokens,
            ChatSystemPrompt = config.ChatSystemPrompt
        };

        return promptExecutionSettings;
    }
}