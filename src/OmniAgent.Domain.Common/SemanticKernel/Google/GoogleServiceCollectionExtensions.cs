using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel.TextToImage;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.Google;

public static class GoogleServiceCollectionExtensions
{
    [Experimental("SKEXP0001")]
    public static IServiceCollection AddGoogleTextToImage(
        this IServiceCollection services,
        string modelId,
        string apiKey,
        HttpClient? httpClient = null,
        string? serviceId = null)
    {
        Check.NotNull(services, nameof(services));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        GoogleTextToImageService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>()
            );

        services.AddKeyedSingleton<ITextToImageService>(serviceId, (Func<IServiceProvider, object?, GoogleTextToImageService>) Factory);

        return services;
    }

    [Experimental("SKEXP0001")]
    public static IServiceCollection AddGoogleTextToVideo(
        this IServiceCollection services,
        string modelId,
        string apiKey,
        HttpClient? httpClient = null,
        string? serviceId = null,
        IServiceProvider? rootServiceProvider = null)
    {
        Check.NotNull(services, nameof(services));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        GoogleTextToVideoService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                rootServiceProvider ?? serviceProvider
            );

        services.AddKeyedSingleton<ITextToVideoService>(serviceId, (Func<IServiceProvider, object?, GoogleTextToVideoService>) Factory);

        return services;
    }
}