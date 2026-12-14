using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.Ollama;
using Volo.Abp;

namespace OmniAgent.Agents.Providers.Ollama;

public class OllamaLanguageModelConfigurer : AgentKernelConfigurerBase, IAgentLanguageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Ollama;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        var endpoint = ResolveEndpoint(config.Endpoint);
        if (endpoint == null)
        {
            throw new UserFriendlyException(L["Validation:Required", L["TextModelEndpoint"]]);
        }

        httpClient.BaseAddress = endpoint;
        builder.AddOllamaChatCompletion(config.Model!, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new OllamaPromptExecutionSettings
        {
            TopP = (float?) config.TopP,
            Temperature = (float?) config.Temperature
        };

        return promptExecutionSettings;
    }
}