using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace OmniAgent.SemanticKernel.HuggingFace;

public sealed class HuggingFaceEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private const string BaseUrl = "https://router.huggingface.co/hf-inference/models";
    private readonly HttpClient _httpClient;
    private readonly string _model;
    private readonly Uri _endpoint;
    private readonly string _apiKey;
    private readonly EmbeddingGeneratorMetadata _metadata;

    public HuggingFaceEmbeddingGenerator(
        string modelId,
        string apiKey,
        HttpClient httpClient,
        Uri? endpoint = null)
    {
        _model = modelId;
        _apiKey = apiKey;
        _endpoint = endpoint ?? new Uri(BaseUrl);
        _httpClient = httpClient;

        _metadata = new EmbeddingGeneratorMetadata(providerUri: endpoint, defaultModelId: modelId);
    }

    private HttpRequestMessage CreateRequestMessage(HttpMethod method, string requestUri, object? content = null)
    {
        var request = new HttpRequestMessage(method, requestUri);

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (content != null)
        {
            request.Content = JsonContent.Create(content);
        }

        return request;
    }

    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        var data = values.ToList();
        if (data.Count == 0)
        {
            return [];
        }

        var requestBody = new
        {
            inputs = data
        };
        var requestMessage = CreateRequestMessage(HttpMethod.Post, $"{_endpoint}/{_model}/pipeline/feature-extraction", requestBody);
        var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
        response.EnsureSuccessStatusCode();

        List<ReadOnlyMemory<float>>? embeddings = null;
        try
        {
            embeddings = await response.Content.ReadFromJsonAsync<List<ReadOnlyMemory<float>>>(cancellationToken: cancellationToken);
        }
        catch
        {
            // ignored
        }

        if (embeddings is null)
        {
            throw new InvalidOperationException("No embeddings were returned from the service");
        }

        return new GeneratedEmbeddings<Embedding<float>>(
            embeddings.Select(e => new Embedding<float>(e))
        );
    }

    public void Dispose()
    {
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return
            serviceKey is null ? null :
            serviceType.IsInstanceOfType(this) ? this :
            serviceType == typeof(EmbeddingGeneratorMetadata) ? _metadata :
            null;
    }
}