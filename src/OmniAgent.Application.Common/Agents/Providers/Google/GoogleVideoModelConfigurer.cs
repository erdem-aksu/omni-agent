using System;
using System.Collections.Generic;
using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel.Google;
using Volo.Abp.Data;

#pragma warning disable SKEXP0070
#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0010

namespace OmniAgent.Agents.Providers.Google;

public class GoogleVideoModelConfigurer : AgentKernelConfigurerBase, IAgentVideoModelConfigurer
{
    public string ProviderId => AgentModelProviderIds.Google;

    private readonly IServiceProvider _serviceProvider;

    public GoogleVideoModelConfigurer(
        IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public PromptExecutionSettings Configure(IKernelBuilder builder, AgentModelConfigDto config, HttpClient httpClient)
    {
        ValidateApiKey(config.VideoApiKey, "VideoModelApiKey");

        builder.AddGoogleTextToVideo(config.VideoModel!, apiKey: config.VideoApiKey!, httpClient: httpClient, rootServiceProvider: _serviceProvider);
        var settings = new GoogleTextToVideoPromptExecutionSettings
        {
            AspectRatio = "16:9",
            Duration = 5,
            ExtensionData = new Dictionary<string, object>()
        };

        if (config.GetProperty<string?>(AgentModelExtraKeys.VideoAspectRatio) is { Length: > 0 } aspectRatio)
        {
            settings.AspectRatio = aspectRatio;
        }

        if (config.GetProperty<string?>(AgentModelExtraKeys.VideoResolution) is { Length: > 0 } resolution)
        {
            settings.Resolution = resolution;
        }

        if (config.GetProperty<string?>(AgentModelExtraKeys.VideoNegativePrompt) is { Length: > 0 } negativePrompt)
        {
            settings.NegativePrompt = negativePrompt;
        }

        if (config.GetProperty<int?>(AgentModelExtraKeys.VideoDuration) is { } duration)
        {
            settings.Duration = duration;
        }

        if (config.GetProperty<bool?>(AgentModelExtraKeys.UseAgentImageGeneration) is { } useAgentImageGeneration)
        {
            settings.UseAgentImageGeneration = useAgentImageGeneration;
        }

        if (config.GetProperty<bool?>(AgentModelExtraKeys.UseAgentAudioGeneration) is { } useAgentAudioGeneration)
        {
            settings.UseAgentAudioGeneration = useAgentAudioGeneration;
        }

        PromptExecutionSettings promptExecutionSettings = settings;

        return promptExecutionSettings;
    }
}