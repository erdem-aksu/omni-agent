using System;
using System.Collections.Generic;
using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using OpenAI.Images;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Xai;

public class XaiImageModelConfigurer : AgentKernelConfigurerBase, IAgentImageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Xai;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ImageApiKey, "ImageModelApiKey");

        httpClient.BaseAddress = ResolveEndpoint(config.ImageEndpoint) ?? new Uri("https://api.x.ai/v1");
        builder.AddOpenAITextToImage(config.ImageApiKey!, modelId: config.ImageModel!, httpClient: httpClient);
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

        PromptExecutionSettings promptExecutionSettings = settings;

        return promptExecutionSettings;
    }
}