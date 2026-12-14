using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Services;
using Newtonsoft.Json.Linq;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.SemanticKernel.Google;

[Experimental("SKEXP0001")]
public sealed class GoogleTextToVideoService : ITextToVideoService, IDisposable
{
    private readonly Client _client;
    private readonly HttpClient _httpClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly string _modelId;
    private readonly Dictionary<string, object?> _attributes = new();

    public IReadOnlyDictionary<string, object?> Attributes => _attributes;

    public string ModelId => _modelId;

    public GoogleTextToVideoService(
        string modelId,
        string apiKey,
        HttpClient httpClient,
        IServiceProvider serviceProvider)
    {
        _modelId = modelId;
        _client = new Client(apiKey: apiKey);
        _httpClient = httpClient;
        _serviceProvider = serviceProvider;

        _attributes.Add(AIServiceExtensions.ModelIdKey, modelId);
    }

    private record VideoContentGenerationResult(
        string? ImagePrompt = null,
        string? VideoPrompt = null,
        string? ImageUrl = null);

    private async Task<VideoContentGenerationResult> GenerateAIVideoContentAsync(string text, Kernel? kernel, GoogleTextToVideoPromptExecutionSettings settings)
    {
        if (kernel == null)
        {
            return new VideoContentGenerationResult(null, null, settings.ImageUrl);
        }

        var shouldGenerateImage = settings.UseAgentImageGeneration == true && string.IsNullOrEmpty(settings.ImageUrl);
        var shouldGenerateAudio = settings.UseAgentAudioGeneration == true;

        if (!shouldGenerateImage && !shouldGenerateAudio)
        {
            return new VideoContentGenerationResult(null, null, settings.ImageUrl);
        }

        VideoContentGenerationResult? content = null;

        try
        {
            var textGenerationPlugin = _serviceProvider.GetRequiredService<AgentTextGenerationPlugin>();
            await textGenerationPlugin.InitializeAsync(new AgentKernelPluginContext { Kernel = kernel });

            var instructions = new List<string>();
            var jsonFields = new List<string>();

            if (shouldGenerateImage)
            {
                instructions.Add("- Provide a descriptive prompt for image generation that will be used as a keyframe for the video. Must not exceed 200 characters.");
                jsonFields.Add("\"imagePrompt\": \"descriptive image generation prompt\"");
            }

            instructions.Add("- Provide a descriptive prompt for video generation that describes the action. Must not exceed 200 characters.");
            jsonFields.Add("\"videoPrompt\": \"descriptive video generation prompt\"");

            if (shouldGenerateAudio)
            {
                instructions.Add("- Include background music and sound effects description in the video prompt that matches the video's mood and theme.");
            }

            var prompt = $$"""
                           Based on the video prompt: "{{text}}",
                           generate the following assets:
                           {{string.Join("\n", instructions)}}

                           JSON must be parsable correctly and contains all requested fields with requested number of items.
                           Don't include any explanations or additional text outside of the JSON structure.

                           Return a correct full JSON with the following structure:
                           {
                             {{string.Join(",\n  ", jsonFields)}}
                           }
                           """;

            var result = await textGenerationPlugin.GenerateTextAsync(prompt);

            try
            {
                var responseText = result.Trim();

                var jsonStart = responseText.IndexOf('{');
                var jsonEnd = responseText.LastIndexOf('}');

                if (jsonStart >= 0 && jsonEnd > jsonStart)
                {
                    responseText = responseText.Substring(jsonStart, jsonEnd - jsonStart + 1);
                }

                var json = JObject.Parse(responseText);
                content = new VideoContentGenerationResult(
                    json["imagePrompt"]?.ToString(),
                    json["videoPrompt"]?.ToString()
                );
            }
            catch
            {
                // ignored
            }

            if (content == null || (shouldGenerateImage && string.IsNullOrEmpty(content.ImagePrompt)))
            {
                throw new Exception("Failed to parse generated content");
            }

            if (shouldGenerateImage && !string.IsNullOrEmpty(content.ImagePrompt))
            {
                var imageGenerationPlugin = _serviceProvider.GetService<AgentImageGenerationPlugin>();
                if (imageGenerationPlugin != null)
                {
                    await imageGenerationPlugin.InitializeAsync(new AgentKernelPluginContext { Kernel = kernel });
                    var sizeParts = (settings.AspectRatio ?? "16:9").Split(':');
                    var width = int.Parse(sizeParts[0]);
                    var height = int.Parse(sizeParts[1]);

                    var resolution = settings.Resolution ?? "720p";
                    var resolutionInPixels = resolution.EndsWith('p') ? int.Parse(resolution[..^1]) : 720;
                    var maxDimension = Math.Max(width, height);
                    var scale = Math.Min(resolutionInPixels / maxDimension, 1);
                    width *= scale;
                    height *= scale;

                    var imageUrl = await imageGenerationPlugin.GenerateImageAsync(content.ImagePrompt, width, height);

                    content = content with { ImageUrl = imageUrl };
                }
            }

            return content;
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Failed to generate AI video content: {e.Message}", e);
        }
    }

    public async Task<IReadOnlyList<VideoContent>> GetVideoContentsAsync(
        string text,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default)
    {
        var settings = GoogleTextToVideoPromptExecutionSettings.FromExecutionSettings(executionSettings);

        var content = await GenerateAIVideoContentAsync(text, kernel, settings);

        var source = new GenerateVideosSource
        {
            Prompt = !string.IsNullOrEmpty(content.VideoPrompt) ? content.VideoPrompt : text
        };

        if (!string.IsNullOrEmpty(content.ImageUrl))
        {
            var imageBytes = await _httpClient.GetByteArrayAsync(content.ImageUrl, cancellationToken);

            source.Image = new Image
            {
                ImageBytes = imageBytes,
                MimeType = "image/png"
            };
        }

        var config = new GenerateVideosConfig
        {
            AspectRatio = settings.AspectRatio,
            DurationSeconds = settings.Duration,
            PersonGeneration = "allow_all",
            NegativePrompt = settings.NegativePrompt,
            NumberOfVideos = 1,
            Resolution = settings.Resolution ?? "720p"
        };

        var operation = await _client.Models.GenerateVideosAsync(
            model: _modelId,
            source: source,
            config: config
        );

        var startTime = DateTime.UtcNow;
        var timeout = TimeSpan.FromMinutes(15);

        while (operation.Done != true && DateTime.UtcNow - startTime < timeout)
        {
            await Task.Delay(10000, cancellationToken);
            operation = await _client.Operations.GetAsync(operation, null);
        }

        if (operation.Done != true)
        {
            throw new TimeoutException("Video generation timed out.");
        }

        if (operation.Response?.GeneratedVideos == null || operation.Response.GeneratedVideos.Count == 0)
        {
            throw new InvalidOperationException("No video content generated by Veo.");
        }

        var generatedVideo = operation.Response.GeneratedVideos[0];

        if (string.IsNullOrEmpty(generatedVideo.Video?.Uri) && !(generatedVideo.Video?.VideoBytes?.Length > 0))
        {
            throw new InvalidOperationException("Video data is not available.");
        }

        var videoBytes = generatedVideo.Video.VideoBytes?.Length > 0
            ? generatedVideo.Video.VideoBytes
            : await _httpClient.GetByteArrayAsync(generatedVideo.Video.Uri, cancellationToken);

        if (videoBytes.Length == 0)
        {
            throw new InvalidOperationException("Video content is empty.");
        }

        return
        [
            new VideoContent
            {
                Data = videoBytes,
                MimeType = generatedVideo.Video.MimeType,
                Uri = !string.IsNullOrEmpty(generatedVideo.Video.Uri) ? new Uri(generatedVideo.Video.Uri) : null
            }
        ];
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}