using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Generic;

public class OpenAICompatibleAudioModelConfigurer : AgentKernelConfigurerBase, IAgentAudioModelConfigurer, IAgentModelProtocolConfigurer
{
    public string ProviderId => AgentModelProtocolIds.OpenAICompatibleProviderId;

    public string ProtocolKind => AgentModelProtocolIds.OpenAICompatible;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        var endpoint = ResolveEndpoint(config.AudioEndpoint) ?? ResolveEndpoint(config.ProviderDefaultEndpoint);

        if (endpoint != null)
        {
            httpClient.BaseAddress = endpoint;
        }

        builder.AddOpenAITextToAudio(config.AudioModel!, config.AudioApiKey ?? "not-needed", httpClient: httpClient);

        return new OpenAITextToAudioExecutionSettings
        {
            ModelId = config.AudioModel,
            Voice = config.GetProperty<string>(AgentModelExtraKeys.AudioVoice) ?? "alloy",
            ResponseFormat = config.GetProperty<string>(AgentModelExtraKeys.AudioResponseFormat) ?? "mp3",
            Speed = config.GetProperty<float?>(AgentModelExtraKeys.AudioSpeed) ?? 1.0f
        };
    }
}