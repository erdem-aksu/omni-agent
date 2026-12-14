using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.AzureOpenAI;

public class AzureOpenAiAudioModelConfigurer : AgentKernelConfigurerBase, IAgentAudioModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.AzureOpenAI;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.AudioApiKey, "AudioModelApiKey");

        ValidateApiKey(config.AudioEndpoint, "AudioModelEndpoint");

        builder.AddAzureOpenAITextToAudio(deploymentName: config.AudioModel!, endpoint: config.AudioEndpoint!, apiKey: config.AudioApiKey!, httpClient: httpClient);
        PromptExecutionSettings promptExecutionSettings = new OpenAITextToAudioExecutionSettings
        {
            ModelId = config.AudioModel,
            Voice = config.GetProperty<string>(AgentModelExtraKeys.AudioVoice) ?? "alloy",
            ResponseFormat = config.GetProperty<string>(AgentModelExtraKeys.AudioResponseFormat) ?? "mp3",
            Speed = config.GetProperty<float?>(AgentModelExtraKeys.AudioSpeed) ?? 1.0f
        };

        return promptExecutionSettings;
    }
}