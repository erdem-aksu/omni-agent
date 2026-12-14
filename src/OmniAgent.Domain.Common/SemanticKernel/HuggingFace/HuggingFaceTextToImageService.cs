using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Services;
using Microsoft.SemanticKernel.TextToImage;
using OmniAgent.Extensions;

namespace OmniAgent.SemanticKernel.HuggingFace;

[Experimental("SKEXP0001")]
public sealed class HuggingFaceTextToImageService : ITextToImageService
{
    private const string BaseUrl = "https://router.huggingface.co/hf-inference/models";
    private readonly HttpClient _httpClient;
    private readonly Uri _endpoint;
    private readonly string _apiKey;
    private readonly Dictionary<string, object?> _attributes = new();

    public IReadOnlyDictionary<string, object?> Attributes => _attributes;

    public string ModelId { get; }

    public HuggingFaceTextToImageService(
        string modelId,
        string apiKey,
        HttpClient httpClient,
        Uri? endpoint = null)
    {
        ModelId = modelId;
        _apiKey = apiKey;
        _endpoint = endpoint ?? new Uri(BaseUrl);
        _httpClient = httpClient;

        _attributes.Add(AIServiceExtensions.ModelIdKey, modelId);
    }

    private HttpRequestMessage CreateRequestMessage(HttpMethod method, string requestUri, object? content = null)
    {
        var request = new HttpRequestMessage(method, requestUri);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        request.Headers.Add("X-Use-Cache", "false");

        if (content != null)
        {
            request.Content = JsonContent.Create(content);
        }

        return request;
    }

    public async Task<IReadOnlyList<ImageContent>> GetImageContentsAsync(
        TextContent input,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["inputs"] = input.Text ?? string.Empty
        };

        if (executionSettings?.ExtensionData != null)
        {
            var width = executionSettings.ExtensionData!.GetValueOrDefaultAs<int?>("width");
            var height = executionSettings.ExtensionData!.GetValueOrDefaultAs<int?>("height");
            var parameters = new Dictionary<string, object>();

            if (width.HasValue)
            {
                parameters["width"] = width.Value;
            }

            if (height.HasValue)
            {
                parameters["height"] = height.Value;
            }

            if (parameters.Count > 0)
            {
                requestBody["parameters"] = parameters;
            }
        }

        var requestMessage = CreateRequestMessage(HttpMethod.Post, $"{_endpoint}/{ModelId}", requestBody);
        var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
        response.EnsureSuccessStatusCode();

        var imageBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return
        [
            new ImageContent
            {
                Data = imageBytes,
                MimeType = response.Content.Headers.ContentType?.MediaType ?? "image/png"
            }
        ];
    }
}