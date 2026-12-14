using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace OmniAgent.SemanticKernel;

public static class FunctionCallsProcessor
{
    private const int MaxInflightAutoInvokes = 128;

    private const int MaximumAutoInvokeAttempts = 128;

    private static readonly AsyncLocal<int> s_inflightAutoInvokes = new();

    public static async Task<ChatMessageContent?> ProcessFunctionCallsAsync(
        ChatMessageContent chatMessageContent,
        ChatHistory chatHistory,
        Func<FunctionCallContent, bool> checkIfFunctionAdvertised,
        FunctionChoiceBehaviorConfiguration? behaviorConfiguration,
        Kernel? kernel,
        bool isStreaming,
        CancellationToken cancellationToken)
    {
        chatHistory.Add(chatMessageContent);

        var functionCalls = FunctionCallContent.GetFunctionCalls(chatMessageContent).ToArray();

        List<Task<FunctionResultContext>>? functionTasks = behaviorConfiguration?.Options.AllowConcurrentInvocation == true && functionCalls.Length > 1 ? new(functionCalls.Length) : null;

        for (var functionCallIndex = 0; functionCallIndex < functionCalls.Length; functionCallIndex++)
        {
            var functionCall = functionCalls[functionCallIndex];

            if (!TryValidateFunctionCall(functionCall, checkIfFunctionAdvertised, kernel, behaviorConfiguration, out var function, out var errorMessage))
            {
                AddFunctionCallErrorToChatHistory(chatHistory, functionCall, errorMessage);
                continue;
            }

            AutoFunctionInvocationContext invocationContext =
                new(
                    kernel!,
                    function,
                    result: new(function) { Culture = kernel!.Culture },
                    chatHistory,
                    chatMessageContent
                )
                {
                    Arguments = functionCall.Arguments,
                    FunctionSequenceIndex = functionCallIndex,
                    FunctionCount = functionCalls.Length,
                    CancellationToken = cancellationToken,
                    IsStreaming = isStreaming,
                    ToolCallId = functionCall.Id
                };

            s_inflightAutoInvokes.Value++;

            var functionTask = ExecuteFunctionCallAsync(invocationContext, functionCall, function, kernel, cancellationToken);

            if (functionTasks is not null)
            {
                functionTasks.Add(functionTask);
            }
            else
            {
                var functionResult = await functionTask.ConfigureAwait(false);
                AddFunctionCallResultToChatHistory(chatHistory, functionResult);

                if (functionResult.Context.Terminate)
                {
                    return chatHistory.Last();
                }
            }
        }

        if (functionTasks is not null)
        {
            var terminationRequested = false;

            var resultContexts = await Task.WhenAll(functionTasks).ConfigureAwait(false);
            foreach (var resultContext in resultContexts)
            {
                AddFunctionCallResultToChatHistory(chatHistory, resultContext);

                if (resultContext.Context.Terminate)
                {
                    terminationRequested = true;
                }
            }

            if (terminationRequested)
            {
                return chatHistory.Last();
            }
        }

        return null;
    }

    public static async IAsyncEnumerable<FunctionResultContent> InvokeFunctionCallsAsync(
        ChatMessageContent chatMessageContent,
        Func<FunctionCallContent, bool> checkIfFunctionAdvertised,
        FunctionChoiceBehaviorConfiguration? behaviorConfiguration,
        FunctionChoiceBehaviorOptions options,
        Kernel kernel,
        bool isStreaming,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var functionCalls = FunctionCallContent.GetFunctionCalls(chatMessageContent).ToArray();
        ChatHistory history = [chatMessageContent];

        List<Task<FunctionResultContext>> functionTasks = new(functionCalls.Length);

        for (var functionCallIndex = 0; functionCallIndex < functionCalls.Length; functionCallIndex++)
        {
            var functionCall = functionCalls[functionCallIndex];

            if (!TryValidateFunctionCall(functionCall, checkIfFunctionAdvertised, kernel, behaviorConfiguration, out var function, out var errorMessage))
            {
                yield return GenerateResultContent(functionCall, result: null, errorMessage);
                continue;
            }

            AutoFunctionInvocationContext invocationContext =
                new(
                    kernel,
                    function,
                    result: new(function) { Culture = kernel.Culture },
                    history,
                    chatMessageContent
                )
                {
                    Arguments = functionCall.Arguments,
                    FunctionSequenceIndex = functionCallIndex,
                    FunctionCount = functionCalls.Length,
                    CancellationToken = cancellationToken,
                    IsStreaming = isStreaming,
                    ToolCallId = functionCall.Id
                };

            s_inflightAutoInvokes.Value++;

            functionTasks.Add(ExecuteFunctionCallAsync(invocationContext, functionCall, function, kernel, cancellationToken));
        }

        var resultContexts = await Task.WhenAll(functionTasks).ConfigureAwait(false);
        foreach (var resultContext in resultContexts)
        {
            yield return GenerateResultContent(resultContext);
        }
    }

    private static bool TryValidateFunctionCall(
        FunctionCallContent functionCall,
        Func<FunctionCallContent, bool> checkIfFunctionAdvertised,
        Kernel? kernel,
        FunctionChoiceBehaviorConfiguration? behaviorConfiguration,
        [NotNullWhen(true)] out KernelFunction? function,
        out string? errorMessage)
    {
        function = null;

        if (functionCall.Exception is not null)
        {
            errorMessage = $"Error: Function call processing failed. Correct yourself. {functionCall.Exception.Message}";
            return false;
        }

        if (!checkIfFunctionAdvertised(functionCall))
        {
            errorMessage = "Error: Function call request for a function that wasn't defined. Correct yourself.";
            return false;
        }

        if (kernel?.Plugins.TryGetFunction(functionCall.PluginName, functionCall.FunctionName, out function) ?? false)
        {
            errorMessage = null;
            return true;
        }

        if (behaviorConfiguration?.Functions?.FirstOrDefault(f => f.Name == functionCall.FunctionName) is { } functionConfig)
        {
            function = functionConfig;
            errorMessage = null;
            return true;
        }

        errorMessage = "Error: Requested function could not be found. Correct yourself.";
        return false;
    }

    private record struct FunctionResultContext(AutoFunctionInvocationContext Context, FunctionCallContent FunctionCall, string? Result, string? ErrorMessage);

    private static async Task<FunctionResultContext> ExecuteFunctionCallAsync(
        AutoFunctionInvocationContext invocationContext,
        FunctionCallContent functionCall,
        KernelFunction function,
        Kernel kernel,
        CancellationToken cancellationToken)
    {
        try
        {
            invocationContext = await OnAutoFunctionInvocationAsync(
                    kernel,
                    invocationContext,
                    async (context) =>
                    {
                        if (context.Terminate)
                        {
                            return;
                        }

                        context.Result = await function.InvokeAsync(kernel, context.Arguments, cancellationToken: cancellationToken).ConfigureAwait(false);
                    }
                )
                .ConfigureAwait(false);
        }
        catch (Exception e)
        {
            return new FunctionResultContext(invocationContext, functionCall, null, $"Error: Exception while invoking function. {e.Message}");
        }

        var stringResult = ProcessFunctionResult(invocationContext.Result.GetValue<object>() ?? string.Empty);
        return new FunctionResultContext(invocationContext, functionCall, stringResult, null);
    }

    private static void AddFunctionCallResultToChatHistory(ChatHistory chatHistory, FunctionResultContext resultContext)
    {
        var message = new ChatMessageContent(role: AuthorRole.Tool, [GenerateResultContent(resultContext)]);
        chatHistory.Add(message);
    }

    private static void AddFunctionCallErrorToChatHistory(ChatHistory chatHistory, FunctionCallContent functionCall, string? errorMessage)
    {
        var message = new ChatMessageContent(role: AuthorRole.Tool, [GenerateResultContent(functionCall, result: null, errorMessage)]);
        chatHistory.Add(message);
    }

    private static FunctionResultContent GenerateResultContent(FunctionResultContext resultContext)
    {
        return GenerateResultContent(resultContext.FunctionCall, resultContext.Result, resultContext.ErrorMessage);
    }

    private static FunctionResultContent GenerateResultContent(FunctionCallContent functionCall, string? result, string? errorMessage)
    {
        return new FunctionResultContent(functionCall.FunctionName, functionCall.PluginName, functionCall.Id, result ?? errorMessage ?? string.Empty);
    }

    private static async Task<AutoFunctionInvocationContext> OnAutoFunctionInvocationAsync(
        Kernel kernel,
        AutoFunctionInvocationContext context,
        Func<AutoFunctionInvocationContext, Task> functionCallCallback)
    {
        await InvokeFilterOrFunctionAsync(kernel.AutoFunctionInvocationFilters, functionCallCallback, context).ConfigureAwait(false);

        return context;
    }

    private static async Task InvokeFilterOrFunctionAsync(
        IList<IAutoFunctionInvocationFilter>? autoFunctionInvocationFilters,
        Func<AutoFunctionInvocationContext, Task> functionCallCallback,
        AutoFunctionInvocationContext context,
        int index = 0)
    {
        if (autoFunctionInvocationFilters is { Count: > 0 } && index < autoFunctionInvocationFilters.Count)
        {
            await autoFunctionInvocationFilters[index]
                .OnAutoFunctionInvocationAsync(
                    context,
                    ctx => InvokeFilterOrFunctionAsync(autoFunctionInvocationFilters, functionCallCallback, ctx, index + 1)
                )
                .ConfigureAwait(false);
        }
        else
        {
            await functionCallCallback(context).ConfigureAwait(false);
        }
    }

    public static string ProcessFunctionResult(object functionResult)
    {
        if (functionResult is string stringResult)
        {
            return stringResult;
        }

        // This is an optimization to use ChatMessageContent content directly  
        // without unnecessary serialization of the whole message content class.  
        if (functionResult is ChatMessageContent chatMessageContent)
        {
            return chatMessageContent.ToString();
        }

        // Same optimization but for a enumerable of ChatMessageContent
        if (functionResult is IEnumerable<ChatMessageContent> chatMessageContents)
        {
            return string.Join(",", chatMessageContents.Select(c => c.ToString()));
        }

        return JsonSerializer.Serialize(functionResult);
    }

    [return: NotNullIfNotNull(nameof(behavior))]
    public static FunctionChoiceBehaviorConfiguration? GetConfiguration(
        FunctionChoiceBehavior? behavior,
        ChatHistory chatHistory,
        int requestIndex,
        Kernel? kernel)
    {
        if (behavior is null)
        {
            return null;
        }

        var configuration = behavior.GetConfiguration(
            new FunctionChoiceBehaviorConfigurationContext(chatHistory)
            {
                Kernel = kernel,
                RequestSequenceIndex = requestIndex
            }
        );

        configuration.AutoInvoke = kernel is not null && configuration.AutoInvoke;

        var maximumAutoInvokeAttempts = configuration.AutoInvoke ? MaximumAutoInvokeAttempts : 0;
        if (requestIndex >= maximumAutoInvokeAttempts || s_inflightAutoInvokes.Value >= MaxInflightAutoInvokes)
        {
            configuration.AutoInvoke = false;
        }

        return configuration;
    }
}