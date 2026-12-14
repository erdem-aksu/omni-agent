using System.Collections.Generic;
using System.Net.Http;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using OpenAI.Images;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.AzureOpenAI;

public class AzureOpenAiImageModelConfigurer : AgentKernelConfigurerBase, IAgentImageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.AzureOpenAI;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ImageApiKey, "ImageModelApiKey");

        builder.AddAzureOpenAITextToImage(deploymentName: null!, endpoint: config.ImageEndpoint!, modelId: config.ImageModel!, apiKey: config.ImageApiKey!, httpClient: httpClient);
        var settings = new AzureOpenAIPromptExecutionSettings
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