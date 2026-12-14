using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.HuggingFace;

namespace OmniAgent.Agents.Providers.HuggingFace;

public class HuggingFaceLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.HuggingFace;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ApiKey, "TextModelApiKey");

        var endpoint = ResolveEndpoint(config.Endpoint);
        builder.AddHuggingFaceChatCompletion(config.Model!, apiKey: config.ApiKey!, endpoint: endpoint, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new HuggingFacePromptExecutionSettings
        {
            Temperature = (float) config.Temperature,
            MaxTokens = config.MaxOutputTokens,
            TopP = (float) config.TopP,
            PresencePenalty = (float) config.PresencePenalty
        };

        return promptExecutionSettings;
    }
}