using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.TextToImage;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.Google;

public static class GoogleKernelBuilderExtensions
{
    [Experimental("SKEXP0001")]
    public static IKernelBuilder AddGoogleTextToImage(
        this IKernelBuilder builder,
        string modelId,
        string apiKey,
        string? serviceId = null,
        HttpClient? httpClient = null)
    {
        Check.NotNull(builder, nameof(builder));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        GoogleTextToImageService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>()
            );

        builder.Services.AddKeyedSingleton<ITextToImageService>(serviceId, (Func<IServiceProvider, object?, GoogleTextToImageService>) Factory);

        return builder;
    }

    [Experimental("SKEXP0001")]
    public static IKernelBuilder AddGoogleTextToVideo(
        this IKernelBuilder builder,
        string modelId,
        string apiKey,
        string? serviceId = null,
        HttpClient? httpClient = null,
        IServiceProvider? rootServiceProvider = null)
    {
        Check.NotNull(builder, nameof(builder));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        GoogleTextToVideoService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                rootServiceProvider ?? serviceProvider
            );

        builder.Services.AddKeyedSingleton<ITextToVideoService>(serviceId, (Func<IServiceProvider, object?, GoogleTextToVideoService>) Factory);

        return builder;
    }
}