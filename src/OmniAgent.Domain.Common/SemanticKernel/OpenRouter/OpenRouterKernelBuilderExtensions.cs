using System;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.TextGeneration;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.OpenRouter;

public static class OpenRouterKernelBuilderExtensions
{
    public static IKernelBuilder AddOpenRouterChatCompletion(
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

        OpenRouterChatCompletionService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetRequiredService<HttpClient>(),
                endpoint
            );

        builder.Services.AddKeyedSingleton<IChatCompletionService>(serviceId, (Func<IServiceProvider, object?, OpenRouterChatCompletionService>) Factory);
        builder.Services.AddKeyedSingleton<ITextGenerationService>(serviceId, (Func<IServiceProvider, object?, OpenRouterChatCompletionService>) Factory);

        return builder;
    }
}