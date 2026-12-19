using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents.Budget;

public class BudgetedChatCompletionService : IChatCompletionService
{
    private readonly IChatCompletionService _inner;
    private readonly ITokenBudget _budget;
    private readonly Guid _agentId;
    private readonly string _exceededMessage;

    public BudgetedChatCompletionService(IChatCompletionService inner, ITokenBudget budget, Guid agentId, string exceededMessage)
    {
        _inner = inner;
        _budget = budget;
        _agentId = agentId;
        _exceededMessage = exceededMessage;
    }

    public IReadOnlyDictionary<string, object?> Attributes => _inner.Attributes;

    public static void Decorate(IServiceCollection services, Func<IChatCompletionService, IChatCompletionService> wrap)
    {
        for (var i = 0; i < services.Count; i++)
        {
            var descriptor = services[i];
            if (descriptor.ServiceType != typeof(IChatCompletionService))
            {
                continue;
            }

            services[i] = descriptor.IsKeyedService
                ? new ServiceDescriptor(
                    descriptor.ServiceType,
                    descriptor.ServiceKey,
                    (provider, key) => wrap((IChatCompletionService) (descriptor.KeyedImplementationInstance
                        ?? descriptor.KeyedImplementationFactory?.Invoke(provider, key)
                        ?? ActivatorUtilities.CreateInstance(provider, descriptor.KeyedImplementationType!))),
                    descriptor.Lifetime)
                : new ServiceDescriptor(
                    descriptor.ServiceType,
                    provider => wrap((IChatCompletionService) (descriptor.ImplementationInstance
                        ?? descriptor.ImplementationFactory?.Invoke(provider)
                        ?? ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType!))),
                    descriptor.Lifetime);
        }
    }

    public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureAvailableAsync();

        var inputLength = GetLength(chatHistory);
        var results = await _inner.GetChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken);

        var tokens = results.Select(x => TokenUsageReader.Read(x.Metadata, x.InnerContent)).DefaultIfEmpty(0).Max();
        await ReportAsync(tokens > 0 ? tokens : Estimate(inputLength + results.Sum(x => x.Content?.Length ?? 0)));

        return results;
    }

    public async IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await EnsureAvailableAsync();

        var inputLength = GetLength(chatHistory);
        long tokens = 0;
        long outputLength = 0;

        try
        {
            await foreach (var chunk in _inner.GetStreamingChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken))
            {
                tokens = Math.Max(tokens, TokenUsageReader.Read(chunk.Metadata, chunk.InnerContent));
                outputLength += chunk.Content?.Length ?? 0;

                yield return chunk;
            }
        }
        finally
        {
            await ReportAsync(tokens > 0 ? tokens : Estimate(inputLength + outputLength));
        }
    }

    private async Task EnsureAvailableAsync()
    {
        AutomationRunContext.ThrowIfBudgetExceeded();

        bool available;
        try
        {
            available = await _budget.IsAvailableAsync(_agentId);
        }
        catch
        {
            // ignore: an unreachable budget service must not stop every agent
            return;
        }

        if (!available)
        {
            throw new InvalidOperationException(_exceededMessage);
        }
    }

    private async Task ReportAsync(long tokens)
    {
        AutomationRunContext.RecordModelRequest(tokens);

        try
        {
            await _budget.ReportAsync(_agentId, tokens);
        }
        catch
        {
            // ignore
        }
    }

    private static long GetLength(ChatHistory chatHistory) => chatHistory.Sum(x => (long) (x.Content?.Length ?? 0));

    // Roughly four characters per token, for providers that report no usage.
    private static long Estimate(long characters) => characters / 4;
}