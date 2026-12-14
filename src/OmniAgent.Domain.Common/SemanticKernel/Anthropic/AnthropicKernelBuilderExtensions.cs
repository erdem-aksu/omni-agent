using System;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.TextGeneration;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.Anthropic;

public static class AnthropicKernelBuilderExtensions
{
    public static IKernelBuilder AddAnthropicChatCompletion(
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

        AnthropicChatCompletionService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                httpClient ?? serviceProvider.GetService<HttpClient>(),
                endpoint
            );

        builder.Services.AddKeyedSingleton<IChatCompletionService>(serviceId, (Func<IServiceProvider, object?, AnthropicChatCompletionService>) Factory);
        builder.Services.AddKeyedSingleton<ITextGenerationService>(serviceId, (Func<IServiceProvider, object?, AnthropicChatCompletionService>) Factory);

        return builder;
    }
}