using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using OmniAgent.SemanticKernel;

#pragma warning disable SKEXP0001

namespace OmniAgent.Agents.Plugins;

public class AgentVideoGenerationPlugin : BaseAgentPlugin, IAgentVideoGenerationPlugin
{
    private IAgentFileProvider FileProvider => LazyServiceProvider.LazyGetRequiredService<IAgentFileProvider>();

    public async Task<string> GenerateVideoAsync(
        string prompt,
        [Description("Optional width of the video")]
        int? width = null,
        [Description("Optional height of the video")]
        int? height = null,
        [Description("Optional image URL to use for video generation (e.g. for image-to-video)")]
        string? imageUrl = null,
        [Description("Optional audio URL to use for video generation (e.g. for background music)")]
        string? audioUrl = null)
    {
        try
        {
            var videoGenerationService = Kernel.Services.GetService<ITextToVideoService>();

            if (videoGenerationService == null)
            {
                throw new Exception("Video generation service is not configured for this agent");
            }

            var videoPromptExecutionSettings = Kernel.Data.TryGetValue("VideoPromptExecutionSettings", out var settings)
                ? settings as PromptExecutionSettings
                : null;
            var clonedPromptExecutionSettings = videoPromptExecutionSettings?.Clone() ?? new PromptExecutionSettings();

            if (width.HasValue || height.HasValue)
            {
                clonedPromptExecutionSettings.ExtensionData ??= new Dictionary<string, object>();
                if (width.HasValue)
                {
                    clonedPromptExecutionSettings.ExtensionData["width"] = width.Value;
                }

                if (height.HasValue)
                {
                    clonedPromptExecutionSettings.ExtensionData["height"] = height.Value;
                }
            }

            var videoContents = await videoGenerationService.GetVideoContentsAsync(prompt, clonedPromptExecutionSettings, Kernel);

            var videoContent = videoContents.ElementAtOrDefault(0);

            if (videoContent?.Uri != null)
            {
                return videoContent.Uri.ToString();
            }

            if (videoContent?.Data != null)
            {
                var imageData = videoContent.Data.Value.ToArray();

                var fileName = Guid.NewGuid().ToString("N") + ".mp4";
                var fileUrl = await FileProvider.SaveAsync(imageData, fileName);
                return fileUrl;
            }

            throw new Exception("Failed to generate video - no video data or URI returned");
        }
        catch (Exception ex)
        {
            throw new Exception($"Error generating video: {ex.Message}");
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GenerateVideoAsync, "GenerateVideo", "Generates a video based on the provided prompt and returns the video URL. Optional parameters: width, height, imageUrl (for image-to-video), audioUrl (for background music).")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}