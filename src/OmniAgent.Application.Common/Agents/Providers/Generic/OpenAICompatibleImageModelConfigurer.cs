using System.Collections.Generic;
using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using OpenAI.Images;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Generic;

public class OpenAICompatibleImageModelConfigurer : AgentKernelConfigurerBase, IAgentImageModelConfigurer, IAgentModelProtocolConfigurer
{
    public string ProviderId => AgentModelProtocolIds.OpenAICompatibleProviderId;

    public string ProtocolKind => AgentModelProtocolIds.OpenAICompatible;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        var endpoint = ResolveEndpoint(config.ImageEndpoint) ?? ResolveEndpoint(config.ProviderDefaultEndpoint);
        httpClient.BaseAddress = endpoint;
        builder.AddOpenAITextToImage(config.ImageApiKey ?? "not-needed", modelId: config.ImageModel!, httpClient: httpClient);

        var settings = new OpenAITextToImageExecutionSettings
        {
            ModelId = config.ImageModel!,
            ResponseFormat = GeneratedImageFormat.Bytes,
            ExtensionData = new Dictionary<string, object>()
        };

        if (config.GetProperty<int?>(AgentModelExtraKeys.ImageWidth) is { } width)
        {
            settings.ExtensionData["width"] = width;
        }

        if (config.GetProperty<int?>(AgentModelExtraKeys.ImageHeight) is { } height)
        {
            settings.ExtensionData["height"] = height;
        }

        return settings;
    }
}