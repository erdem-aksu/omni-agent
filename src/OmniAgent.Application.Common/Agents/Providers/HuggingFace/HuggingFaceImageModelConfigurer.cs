using System.Collections.Generic;
using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.HuggingFace;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.HuggingFace;

public class HuggingFaceImageModelConfigurer : AgentKernelConfigurerBase, IAgentImageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.HuggingFace;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ImageApiKey, "ImageModelApiKey");

        var endpoint = ResolveEndpoint(config.ImageEndpoint);
        builder.AddHuggingFaceTextToImage(config.ImageModel!, apiKey: config.ImageApiKey!, endpoint: endpoint, httpClient: httpClient);
        var settings = new PromptExecutionSettings
        {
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

        PromptExecutionSettings promptExecutionSettings = settings;

        return promptExecutionSettings;
    }
}