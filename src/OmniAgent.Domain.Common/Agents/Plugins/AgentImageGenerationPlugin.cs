using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Microsoft.SemanticKernel.TextToImage;

#pragma warning disable SKEXP0001

namespace OmniAgent.Agents.Plugins;

public class AgentImageGenerationPlugin : BaseAgentPlugin, IAgentImageGenerationPlugin
{
    private IAgentFileProvider FileProvider => LazyServiceProvider.LazyGetRequiredService<IAgentFileProvider>();

    private readonly Dictionary<Type, Action<PromptExecutionSettings, int?, int?>> _imageSettingSetters = new()
    {
        [typeof(OpenAITextToImageExecutionSettings)] = (settings, width, height) =>
        {
            var s = (OpenAITextToImageExecutionSettings) settings;
            var validSizes = new HashSet<(int, int)>
            {
                (256, 256),
                (512, 512),
                (1024, 1024),
                (1792, 1024),
                (1024, 1792)
            };
            width ??= 1024;
            height ??= 1024;
            if (validSizes.Contains((width.Value, height.Value)))
            {
                s.Size = (width.Value, height.Value);
            }
        }
    };

    public async Task<string> GenerateImageAsync(
        string prompt,
        [Description("Optional width of the generated image in pixels. Default is 1024.")]
        int? width = null,
        [Description("Optional height of the generated image in pixels. Default is 1024.")]
        int? height = null)
    {
        try
        {
            var imageGenerationService = Kernel.Services.GetService<ITextToImageService>();

            if (imageGenerationService == null)
            {
                throw new Exception("Image generation service is not configured for this agent");
            }

            var imagePromptExecutionSettings = Kernel.Data.TryGetValue("ImagePromptExecutionSettings", out var settings)
                ? settings as PromptExecutionSettings
                : null;
            var clonedSettings = imagePromptExecutionSettings?.Clone() ?? new PromptExecutionSettings();

            if (width.HasValue || height.HasValue)
            {
                if (_imageSettingSetters.TryGetValue(clonedSettings.GetType(), out var setter))
                {
                    setter(clonedSettings, width, height);
                }
                else
                {
                    width ??= 1024;
                    height ??= 1024;
                    clonedSettings.ExtensionData ??= new Dictionary<string, object>();
                    clonedSettings.ExtensionData["width"] = width.Value;
                    clonedSettings.ExtensionData["height"] = height.Value;
                }
            }

            var imageContents = await imageGenerationService.GetImageContentsAsync(prompt, clonedSettings);

            var imageContent = imageContents.ElementAtOrDefault(0);

            if (imageContent?.Uri != null)
            {
                return imageContent.Uri.ToString();
            }

            if (imageContent?.Data != null)
            {
                var imageData = imageContent.Data.Value.ToArray();

                var fileName = Guid.NewGuid().ToString("N") + ".png";
                var fileUrl = await FileProvider.SaveAsync(imageData, fileName);
                return fileUrl;
            }

            throw new Exception("Failed to generate image - no image data or url returned");
        }
        catch (Exception ex)
        {
            throw new Exception($"Error generating image: {ex.Message}");
        }
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GenerateImageAsync, "GenerateImage", "Generates an image based on the provided prompt and returns the image URL")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}