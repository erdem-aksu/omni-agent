using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel.TextToImage;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.HuggingFace;

public static class HuggingFaceServiceCollectionExtensions
{
    [Experimental("SKEXP0001")]
    public static IServiceCollection AddHuggingFaceTextToImage(
        this IServiceCollection services,
        string modelId,
        string apiKey,
        Uri? endpoint = null,
        HttpClient? httpClient = null,
        string? serviceId = null)
    {
        Check.NotNull(services, nameof(services));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        HuggingFaceTextToImageService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                endpoint
            );

        services.AddKeyedSingleton<ITextToImageService>(serviceId, (Func<IServiceProvider, object?, HuggingFaceTextToImageService>) Factory);

        return services;
    }

    public static IServiceCollection AddHuggingFaceRouterEmbeddingGenerator(
        this IServiceCollection services,
        string modelId,
        string apiKey,
        Uri? endpoint = null,
        HttpClient? httpClient = null,
        string? serviceId = null)
    {
        Check.NotNull(services, nameof(services));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        HuggingFaceEmbeddingGenerator Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                endpoint
            );

        services.AddKeyedSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceId, (Func<IServiceProvider, object?, HuggingFaceEmbeddingGenerator>) Factory);

        return services;
    }
}