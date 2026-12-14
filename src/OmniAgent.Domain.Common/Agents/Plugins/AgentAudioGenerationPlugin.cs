using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Microsoft.SemanticKernel.TextToAudio;

#pragma warning disable SKEXP0001

namespace OmniAgent.Agents.Plugins;

public class AgentAudioGenerationPlugin : BaseAgentPlugin, IAgentAudioGenerationPlugin
{
    private IAgentFileProvider FileProvider => LazyServiceProvider.LazyGetRequiredService<IAgentFileProvider>();

    public async Task<string> GenerateAudioAsync(
        string prompt,
        string? lyrics = null,
        bool? makeInstrumental = null)
    {
        try
        {
            var audioGenerationService = Kernel.Services.GetService<ITextToAudioService>();

            if (audioGenerationService == null)
            {
                throw new Exception("Audio generation service is not configured for this agent");
            }

            var audioPromptExecutionSettings = Kernel.Data.TryGetValue("AudioPromptExecutionSettings", out var settings)
                ? settings as PromptExecutionSettings
                : null;
            var clonedPromptExecutionSettings = audioPromptExecutionSettings?.Clone() ?? new PromptExecutionSettings();

            var audioContents = await audioGenerationService.GetAudioContentsAsync(prompt, clonedPromptExecutionSettings, Kernel);

            var audioContent = audioContents.ElementAtOrDefault(0);

            if (audioContent?.Uri != null)
            {
                return audioContent.Uri.ToString();
            }

            if (audioContent?.Data != null)
            {
                var audioData = audioContent.Data.Value.ToArray();

                var extension = GetExtension(clonedPromptExecutionSettings, audioContent);

                var fileName = Guid.NewGuid().ToString("N") + "." + extension;
                var fileUrl = await FileProvider.SaveAsync(audioData, fileName);
                return fileUrl;
            }

            throw new Exception("Failed to generate audio - no audio data or URI returned");
        }
        catch (Exception ex)
        {
            throw new Exception($"Error generating audio: {ex.Message}");
        }
    }

    private string GetExtension(PromptExecutionSettings? settings, AudioContent? audioContent = null)
    {
        if (!string.IsNullOrEmpty(audioContent?.MimeType))
        {
            return audioContent.MimeType switch
            {
                "audio/mpeg" => "mp3",
                "audio/wav" => "wav",
                "audio/x-wav" => "wav",
                "audio/ogg" => "ogg",
                "audio/aac" => "aac",
                "audio/flac" => "flac",
                "audio/mp4" => "m4a",
                _ => audioContent.MimeType.Split('/').LastOrDefault() ?? "mp3"
            };
        }

        if (settings is OpenAITextToAudioExecutionSettings openAiSettings)
        {
            return openAiSettings.ResponseFormat ?? "mp3";
        }

        if (settings?.ExtensionData != null && settings.ExtensionData.TryGetValue("response_format", out var format))
        {
            return format.ToString() ?? "mp3";
        }

        return "mp3";
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GenerateAudioAsync, "GenerateAudio", "Generates an audio based on the provided prompt and returns the audio URL. Optional parameters: lyrics (for songs), makeInstrumental (true/false).")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}