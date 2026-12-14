using System.Collections.Generic;
using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.Google;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Google;

public class GoogleImageModelConfigurer : AgentKernelConfigurerBase, IAgentImageModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Google;

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.ImageApiKey, "ImageModelApiKey");

        builder.AddGoogleTextToImage(config.ImageModel!, apiKey: config.ImageApiKey!, httpClient: httpClient);
        var settings = new GoogleTextToImagePromptExecutionSettings
        {
            ExtensionData = new Dictionary<string, object>()
        };

        if (config.GetProperty<string?>(AgentModelExtraKeys.ImageAspectRatio) is { Length: > 0 } aspectRatio)
        {
            settings.AspectRatio = aspectRatio;
        }

        if (config.GetProperty<string?>(AgentModelExtraKeys.ImageNegativePrompt) is { Length: > 0 } negativePrompt)
        {
            settings.NegativePrompt = negativePrompt;
        }

        PromptExecutionSettings promptExecutionSettings = settings;

        return promptExecutionSettings;
    }
}