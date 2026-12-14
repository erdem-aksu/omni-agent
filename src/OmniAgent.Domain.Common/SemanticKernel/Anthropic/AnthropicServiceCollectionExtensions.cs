using System;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.TextGeneration;
using Volo.Abp;

namespace OmniAgent.SemanticKernel.Anthropic;

public static class AnthropicServiceCollectionExtensions
{
    public static IServiceCollection AddAnthropicChatCompletion(
        this IServiceCollection services,
        string modelId,
        string apiKey,
        string? serviceId = null,
        Uri? endpoint = null)
    {
        Check.NotNull(services, nameof(services));
        Check.NotNullOrWhiteSpace(modelId, nameof(modelId));
        Check.NotNullOrWhiteSpace(apiKey, nameof(apiKey));

        AnthropicChatCompletionService Factory(IServiceProvider serviceProvider, object? _) =>
            new(
                modelId,
                apiKey,
                serviceProvider.GetService<HttpClient>(),
                endpoint
            );

        services.AddKeyedSingleton<IChatCompletionService>(serviceId, (Func<IServiceProvider, object?, AnthropicChatCompletionService>) Factory);
        services.AddKeyedSingleton<ITextGenerationService>(serviceId, (Func<IServiceProvider, object?, AnthropicChatCompletionService>) Factory);

        return services;
    }
}