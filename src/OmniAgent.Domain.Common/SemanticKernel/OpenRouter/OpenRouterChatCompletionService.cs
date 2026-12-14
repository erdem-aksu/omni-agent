using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Services;
using Microsoft.SemanticKernel.TextGeneration;
using OmniAgent.SemanticKernel.OpenRouter.Models;

namespace OmniAgent.SemanticKernel.OpenRouter;

public sealed class OpenRouterChatCompletionService : IChatCompletionService, ITextGenerationService
{
    private const string BaseUrl = "https://openrouter.ai/api/v1";
    private readonly HttpClient _httpClient;
    private readonly Uri _endpoint;
    private readonly string _apiKey;
    private readonly Dictionary<string, object?> _attributes = new();

    public IReadOnlyDictionary<string, object?> Attributes => _attributes;
    public string ModelId { get; }

    public OpenRouterChatCompletionService(
        string modelId,
        string apiKey,
        HttpClient httpClient,
        Uri? endpoint = null)
    {
        ModelId = modelId;
        _apiKey = apiKey;
        _endpoint = endpoint ?? new Uri($"{BaseUrl}/chat/completions");
        _httpClient = httpClient;

        _attributes.Add(AIServiceExtensions.ModelIdKey, modelId);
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

    public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default)
    {
        var settings = OpenRouterPromptExecutionSettings.FromExecutionSettings(executionSettings);
        var functionConfig = GetFunctionConfiguration(kernel, settings, chatHistory);
        var request = CreateChatCompletionRequest(chatHistory, settings, functionConfig);

        var requestMessage = CreateRequestMessage(HttpMethod.Post, _endpoint.ToString(), request);
        var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<OpenRouterResponse>(cancellationToken: cancellationToken);
        var chatMessageContent = new ChatMessageContent(AuthorRole.Assistant, result?.Choices.FirstOrDefault()?.Message.Content?.ToString() ?? string.Empty)
        {
            Metadata = CreateUsageMetadata(result?.Usage)
        };

        if (result?.Choices.FirstOrDefault()?.Message.ToolCalls?.Count > 0)
        {
            SetFunctionCallContents(chatMessageContent, result.Choices[0].Message.ToolCalls!);

            if (functionConfig.AutoInvoke)
            {
                var lastMessage = await FunctionCallsProcessor.ProcessFunctionCallsAsync(
                        chatMessageContent,
                        chatHistory,
                        content => IsFunctionAvailable(functionConfig.Functions, content),
                        functionConfig.Config!,
                        kernel,
                        isStreaming: false,
                        cancellationToken
                    )
                    .ConfigureAwait(false);

                if (lastMessage != null)
                {
                    return [lastMessage];
                }
            }
        }

        return [chatMessageContent];
    }

    private static Dictionary<string, object?>? CreateUsageMetadata(OpenRouterUsage? usage) =>
        usage == null ? null : new Dictionary<string, object?> { ["TotalTokenCount"] = usage.TotalTokens };

    private static void SetFunctionCallContents(ChatMessageContent chatMessageContent, List<OpenRouterToolCall> toolCalls)
    {
        foreach (var toolCall in toolCalls)
        {
            Exception? exception = null;
            KernelArguments? arguments = null;
            try
            {
                arguments = JsonSerializer.Deserialize<KernelArguments>(toolCall.Function.Arguments?.ToString() ?? string.Empty);
                if (arguments is not null)
                {
                    var names = arguments.Names.ToArray();
                    foreach (var name in names)
                    {
                        arguments[name] = arguments[name]?.ToString();
                    }
                }
            }
            catch (JsonException ex)
            {
                exception = new KernelException("Error: Function call arguments were invalid JSON.", ex);
            }

            var functionNameSplit = toolCall.Function.Name.Split("-", 2);
            var functionName = functionNameSplit.Length > 1 ? functionNameSplit[1] : toolCall.Function.Name;
            var pluginName = functionNameSplit.Length > 1 ? functionNameSplit[0] : null;

            var functionCallContent = new FunctionCallContent(
                functionName: functionName,
                pluginName: pluginName,
                id: toolCall.Id,
                arguments: arguments
            )
            {
                InnerContent = toolCall,
                Exception = exception
            };

            chatMessageContent.Items.Add(functionCallContent);
        }
    }

    public async IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var settings = OpenRouterPromptExecutionSettings.FromExecutionSettings(executionSettings);
        var functionConfig = GetFunctionConfiguration(kernel, settings, chatHistory);
        var request = CreateChatCompletionRequest(chatHistory, settings, functionConfig);
        request.Stream = true;

        var requestMessage = CreateRequestMessage(HttpMethod.Post, _endpoint.ToString(), request);
        var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (string.IsNullOrEmpty(line) || !line.StartsWith("data: "))
            {
                continue;
            }

            var json = line[6..];
            if (json == "[DONE]")
            {
                break;
            }

            var streamResponse = JsonSerializer.Deserialize<OpenRouterResponse>(json);
            var choice = streamResponse?.Choices.FirstOrDefault();

            if (choice?.Delta == null)
            {
                if (streamResponse?.Usage != null)
                {
                    yield return new StreamingChatMessageContent(AuthorRole.Assistant, string.Empty)
                    {
                        Metadata = CreateUsageMetadata(streamResponse.Usage)
                    };
                }
            }
            else
            {
                var content = choice.Delta.Content?.ToString() ?? string.Empty;
                var streamingContent = new StreamingChatMessageContent(AuthorRole.Assistant, content)
                {
                    Metadata = CreateUsageMetadata(streamResponse!.Usage)
                };

                if (choice.Delta.ToolCalls?.Count > 0)
                {
                    foreach (var (toolCall, index) in choice.Delta.ToolCalls.Select((c, i) => (c, i)))
                    {
                        if (string.IsNullOrEmpty(toolCall.Id) && string.IsNullOrEmpty(toolCall.Function.Name) && string.IsNullOrEmpty(toolCall.Function.Arguments?.ToString()))
                        {
                            continue;
                        }

                        var functionCallUpdate = new StreamingFunctionCallUpdateContent(
                            callId: toolCall.Id,
                            name: toolCall.Function.Name,
                            arguments: toolCall.Function.Arguments?.ToString() ?? string.Empty,
                            functionCallIndex: toolCall.Index ?? index
                        );

                        streamingContent.Items.Add(functionCallUpdate);
                    }
                }

                yield return streamingContent;
            }
        }
    }

    public async Task<IReadOnlyList<TextContent>> GetTextContentsAsync(
        string prompt,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default)
    {
        var chatHistory = new ChatHistory();
        chatHistory.AddUserMessage(prompt);

        var results = await GetChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken);
        return [new TextContent(results[0].Content)];
    }

    public async IAsyncEnumerable<StreamingTextContent> GetStreamingTextContentsAsync(
        string prompt,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var chatHistory = new ChatHistory();
        chatHistory.AddUserMessage(prompt);

        await foreach (var message in GetStreamingChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken))
        {
            yield return new StreamingTextContent(message.Content);
        }
    }

    private OpenRouterRequest CreateChatCompletionRequest(ChatHistory chatHistory, OpenRouterPromptExecutionSettings settings, FunctionConfiguration? functionConfig = null)
    {
        var messages = new List<OpenRouterMessage>();

        if (!string.IsNullOrWhiteSpace(settings.ChatSystemPrompt))
        {
            messages.Add(
                new OpenRouterMessage
                {
                    Role = "system",
                    Content = settings.ChatSystemPrompt
                }
            );
        }

        foreach (var message in chatHistory)
        {
            if (message.Role == AuthorRole.Tool && message.Items.OfType<FunctionResultContent>().FirstOrDefault() is { } functionResult)
            {
                messages.Add(
                    new OpenRouterMessage
                    {
                        Role = "tool",
                        Name = !string.IsNullOrEmpty(functionResult.PluginName) ? functionResult.PluginName + "-" + functionResult.FunctionName : functionResult.FunctionName,
                        ToolCallId = functionResult.CallId,
                        Content = functionResult.Result?.ToString()
                    }
                );

                continue;
            }

            var toolCalls = new List<OpenRouterToolCall>();
            var contentItems = new List<OpenRouterMessageContentItem>();

            foreach (var item in message.Items)
            {
                switch (item)
                {
                    case TextContent textContent:
                        contentItems.Add(
                            new OpenRouterMessageContentItem
                            {
                                Type = "text",
                                Text = textContent.Text
                            }
                        );
                        break;
                    case ImageContent imageContent:
                        contentItems.Add(
                            new OpenRouterMessageContentItem
                            {
                                Type = "image_url",
                                ImageUrl = new OpenRouterMessageContentItemImage
                                {
                                    Url = imageContent.DataUri ?? imageContent.Uri?.ToString()
                                }
                            }
                        );
                        break;
                    case FunctionCallContent functionCallContent:
                        toolCalls.Add(
                            new OpenRouterToolCall
                            {
                                Id = functionCallContent.Id ?? string.Empty,
                                Type = "function",
                                Function = new OpenRouterFunction
                                {
                                    Name = (!string.IsNullOrEmpty(functionCallContent.PluginName) ? functionCallContent.PluginName + "-" : null) + functionCallContent.FunctionName,
                                    Arguments = JsonSerializer.SerializeToNode(functionCallContent.Arguments)
                                }
                            }
                        );
                        break;
                }
            }

            var openRouterMessage = new OpenRouterMessage
            {
                Role = message.Role == AuthorRole.System
                    ? "system"
                    : message.Role == AuthorRole.Assistant
                        ? "assistant"
                        : "user",
                Content = contentItems.Count > 0 ? contentItems : null,
                ToolCalls = toolCalls.Count > 0 ? toolCalls : null
            };

            messages.Add(openRouterMessage);
        }

        var request = new OpenRouterRequest
        {
            Model = settings.ModelId ?? ModelId,
            Messages = messages,
            Stream = false,
            Temperature = settings.Temperature,
            FrequencyPenalty = settings.FrequencyPenalty,
            PresencePenalty = settings.PresencePenalty,
            TopP = settings.TopP,
            MaxTokens = settings.MaxTokens,
            Stop = settings.StopSequences?.ToArray()
        };

        if (functionConfig?.Functions != null)
        {
            request.Tools = functionConfig.Functions.Select(
                    f => new OpenRouterTool
                    {
                        Type = "function",
                        Function = new OpenRouterFunctionDescription
                        {
                            Name = (!string.IsNullOrEmpty(f.Metadata.PluginName) ? f.Metadata.PluginName + "-" : null) + f.Metadata.Name,
                            Description = f.Description,
                            Parameters = FunctionParameters.CreateSchema(f)
                        }
                    }
                )
                .ToList();

            if (functionConfig.Choice == FunctionChoice.Auto || functionConfig.Choice == FunctionChoice.None)
            {
                request.ToolChoice = "auto";
            }
            else if (functionConfig.Choice == FunctionChoice.Required)
            {
                request.ToolChoice = new { type = "function", function = new { name = request.Tools[0].Function.Name } };
            }
            else
            {
                throw new NotSupportedException($"Unsupported function choice '{functionConfig.Choice}'.");
            }
        }

        return request;
    }

    private record FunctionConfiguration(
        List<KernelFunction>? Functions,
        FunctionChoice? Choice,
        FunctionChoiceBehaviorConfiguration? Config,
        bool AutoInvoke);

    private FunctionConfiguration GetFunctionConfiguration(
        Kernel? kernel,
        OpenRouterPromptExecutionSettings settings,
        ChatHistory chatHistory)
    {
        if (settings.FunctionChoiceBehavior is null)
        {
            return new FunctionConfiguration(null, null, null, false);
        }

        var config = settings.FunctionChoiceBehavior?.GetConfiguration(
            new FunctionChoiceBehaviorConfigurationContext(chatHistory) { Kernel = kernel }
        );

        return new FunctionConfiguration(
            Functions: config?.Functions?.ToList(),
            Choice: config?.Choice,
            Config: config,
            AutoInvoke: kernel is not null && (config?.AutoInvoke ?? false)
        );
    }

    private bool IsFunctionAvailable(List<KernelFunction>? functions, FunctionCallContent functionCall)
    {
        if (functions == null)
        {
            return false;
        }

        return functions.Any(
            f =>
                string.Equals(f.Name, functionCall.FunctionName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(f.PluginName, functionCall.PluginName, StringComparison.OrdinalIgnoreCase)
        );
    }
}