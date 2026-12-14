using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.TextToImage;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.HuggingFace;

public static class HuggingFaceKernelBuilderExtensions
{
    [Experimental("SKEXP0001")]
    public static IKernelBuilder AddHuggingFaceTextToImage(
        this IKernelBuilder builder,
        string modelId,
        string apiKey,
        string? serviceId = null,
        Uri? endpoint = null,
        HttpClient? httpClient = null)
    {
        Check.NotNull(builder, nameof(builder));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        HuggingFaceTextToImageService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                endpoint
            );

        builder.Services.AddKeyedSingleton<ITextToImageService>(serviceId, (Func<IServiceProvider, object?, HuggingFaceTextToImageService>) Factory);

        return builder;
    }

    public static IKernelBuilder AddHuggingFaceRouterEmbeddingGenerator(
        this IKernelBuilder builder,
        string modelId,
        string apiKey,
        string? serviceId = null,
        Uri? endpoint = null,
        HttpClient? httpClient = null)
    {
        Check.NotNull(builder, nameof(builder));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        HuggingFaceEmbeddingGenerator Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                endpoint
            );

        builder.Services.AddKeyedSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceId, (Func<IServiceProvider, object?, HuggingFaceEmbeddingGenerator>) Factory);

        return builder;
    }
}