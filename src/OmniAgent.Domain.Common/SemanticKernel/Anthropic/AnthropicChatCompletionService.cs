using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Anthropic.SDK;
using Anthropic.SDK.Common;
using Anthropic.SDK.Messaging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Services;
using Microsoft.SemanticKernel.TextGeneration;
using ChatMessageContent = Microsoft.SemanticKernel.ChatMessageContent;
using ImageContent = Microsoft.SemanticKernel.ImageContent;
using TextContent = Microsoft.SemanticKernel.TextContent;
using Tool = Anthropic.SDK.Common.Tool;

namespace OmniAgent.SemanticKernel.Anthropic;

public class AnthropicChatCompletionService : IChatCompletionService, ITextGenerationService
{
    private Dictionary<string, object?> AttributesInternal { get; } = [];

    private AnthropicClient Client { get; }

    public IReadOnlyDictionary<string, object?> Attributes => AttributesInternal;

    public string ModelId { get; set; }

    private record ToolCallingConfig(
        IList<Tool>? Tools,
        ToolChoice? Choice,
        FunctionChoiceBehaviorConfiguration? Config,
        bool AutoInvoke);

    public AnthropicChatCompletionService(
        string modelId,
        string apiKey,
        HttpClient? httpClient = null,
        Uri? endpoint = null
    )
    {
        Client = new AnthropicClient(new APIAuthentication(apiKey), httpClient);

        if (endpoint != null)
        {
            Client.ApiUrlFormat = $"{endpoint.ToString().TrimEnd('/')}/{{0}}/{{1}}";
        }

        ModelId = modelId;
        AttributesInternal.Add(AIServiceExtensions.ModelIdKey, modelId);
    }

    public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(ChatHistory chatHistory, PromptExecutionSettings? executionSettings = null, Kernel? kernel = null, CancellationToken cancellationToken = default)
    {
        var anthropicExecutionSettings = AnthropicPromptExecutionSettings.FromExecutionSettings(executionSettings);
        var functionCallingConfig = GetFunctionCallingConfiguration(kernel, anthropicExecutionSettings, chatHistory);

        var response = await Client.Messages.GetClaudeMessageAsync(
            new MessageParameters
            {
                Model = anthropicExecutionSettings.ModelId ?? ModelId,
                Messages = CreateChatCompletionMessages(chatHistory),
                System = !string.IsNullOrWhiteSpace(anthropicExecutionSettings.ChatSystemPrompt)
                    ? [new SystemMessage(anthropicExecutionSettings.ChatSystemPrompt)]
                    : null,
                MaxTokens = anthropicExecutionSettings.MaxTokens ?? 4096,
                Metadata = anthropicExecutionSettings.Metadata,
                StopSequences = anthropicExecutionSettings.StopSequences?.ToArray(),
                Temperature = anthropicExecutionSettings.Temperature,
                ToolChoice = functionCallingConfig.Choice,
                Tools = functionCallingConfig.Tools,
                PromptCaching = PromptCacheType.AutomaticToolsAndSystem
            },
            cancellationToken
        );

        var chatMessageContent = CreateChatMessageContent(response);

        if (functionCallingConfig.AutoInvoke && response.ToolCalls.Count > 0)
        {
            var lastMessage = await FunctionCallsProcessor.ProcessFunctionCallsAsync(
                    chatMessageContent,
                    chatHistory,
                    content => IsRequestableTool(functionCallingConfig.Tools, content),
                    functionCallingConfig.Config!,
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

        return [chatMessageContent];
    }

    public async IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
        ChatHistory chatHistory,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var anthropicExecutionSettings = AnthropicPromptExecutionSettings.FromExecutionSettings(executionSettings);
        var functionCallingConfig = GetFunctionCallingConfiguration(kernel, anthropicExecutionSettings, chatHistory);

        var response = Client.Messages.StreamClaudeMessageAsync(
            new MessageParameters
            {
                Model = anthropicExecutionSettings.ModelId ?? ModelId,
                Messages = CreateChatCompletionMessages(chatHistory),
                System = !string.IsNullOrWhiteSpace(anthropicExecutionSettings.ChatSystemPrompt)
                    ? [new SystemMessage(anthropicExecutionSettings.ChatSystemPrompt)]
                    : null,
                MaxTokens = anthropicExecutionSettings.MaxTokens ?? 4096,
                Metadata = anthropicExecutionSettings.Metadata,
                StopSequences = anthropicExecutionSettings.StopSequences?.ToArray(),
                Temperature = anthropicExecutionSettings.Temperature,
                ToolChoice = functionCallingConfig.Choice,
                Tools = functionCallingConfig.Tools,
                PromptCaching = PromptCacheType.AutomaticToolsAndSystem
            },
            cancellationToken
        );

        long inputTokens = 0;

        await foreach (var message in response)
        {
            // Input tokens arrive with the first event, the cumulative output count with later ones.
            if (message.StreamStartMessage?.Usage is { } startUsage)
            {
                inputTokens = CountInputTokens(startUsage);
            }

            var outputTokens = message.Usage?.OutputTokens ?? 0;

            yield return GetStreamingChatMessageContentsFromResponse(
                message,
                outputTokens > 0 ? CreateUsageMetadata(inputTokens + outputTokens) : null
            );
        }
    }

    public async Task<IReadOnlyList<TextContent>> GetTextContentsAsync(string prompt, PromptExecutionSettings? executionSettings = null, Kernel? kernel = null, CancellationToken cancellationToken = default)
    {
        var chatHistory = new ChatHistory
        {
            new ChatMessageContent(AuthorRole.User, prompt)
        };

        var chatMessageContents = await GetChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken);

        return chatMessageContents.Select(content => new TextContent(content.Content)).ToList();
    }

    public async IAsyncEnumerable<StreamingTextContent> GetStreamingTextContentsAsync(
        string prompt,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var chatHistory = new ChatHistory
        {
            new ChatMessageContent(AuthorRole.User, prompt)
        };

        await foreach (var message in GetStreamingChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken))
        {
            yield return new StreamingTextContent(message.Content);
        }
    }

    private static ChatMessageContent CreateChatMessageContent(MessageResponse response)
    {
        var chatMessageContent = new ChatMessageContent
        {
            Role = response.Role == RoleType.Assistant ? AuthorRole.Assistant : AuthorRole.User,
            Metadata = response.Usage == null
                ? null
                : CreateUsageMetadata(CountInputTokens(response.Usage) + response.Usage.OutputTokens)
        };

        foreach (var content in response.Message.Content)
        {
            if (content is not global::Anthropic.SDK.Messaging.TextContent textContent)
            {
                continue;
            }

            chatMessageContent.Items.Add(new TextContent(textContent.Text));
        }

        var toolsCalls = GetFunctionCallContents(response.ToolCalls);

        foreach (var toolCall in toolsCalls)
        {
            chatMessageContent.Items.Add(toolCall);
        }

        return chatMessageContent;
    }

    private static List<FunctionCallContent> GetFunctionCallContents(List<Function> functions)
    {
        List<FunctionCallContent> result = [];

        foreach (var function in functions)
        {
            Exception? exception = null;
            KernelArguments? arguments = null;
            try
            {
                arguments = function.Arguments.Deserialize<KernelArguments>();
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

            var functionNameSplit = function.Name.Split("-", 2);
            var functionName = functionNameSplit.Length > 1 ? functionNameSplit[1] : function.Name;
            var pluginName = functionNameSplit.Length > 1 ? functionNameSplit[0] : null;

            var functionCallContent = new FunctionCallContent(
                functionName: functionName,
                pluginName: pluginName,
                id: function.Id,
                arguments: arguments
            )
            {
                InnerContent = function,
                Exception = exception
            };

            result.Add(functionCallContent);
        }

        return result;
    }

    private static long CountInputTokens(Usage usage) =>
        (long) usage.InputTokens + usage.CacheCreationInputTokens + usage.CacheReadInputTokens;

    private static Dictionary<string, object?> CreateUsageMetadata(long totalTokens) =>
        new() { ["TotalTokenCount"] = totalTokens };

    private static StreamingChatMessageContent GetStreamingChatMessageContentsFromResponse(
        MessageResponse response,
        IReadOnlyDictionary<string, object?>? metadata)
    {
        var streamingContent = new StreamingChatMessageContent(AuthorRole.Assistant, null) { Metadata = metadata };

        if (!string.IsNullOrEmpty(response.Delta?.Text))
        {
            streamingContent.Content = response.Delta.Text;
        }

        if (response.ToolCalls.Count > 0)
        {
            foreach (var toolCall in response.ToolCalls)
            {
                var functionCallUpdate = new StreamingFunctionCallUpdateContent(
                    callId: toolCall.Id,
                    name: toolCall.Name,
                    arguments: toolCall.Arguments?.ToString() ?? string.Empty,
                    functionCallIndex: 0
                );

                streamingContent.Items.Add(functionCallUpdate);
            }
        }

        return streamingContent;
    }

    private static List<Message> CreateChatCompletionMessages(ChatHistory chatHistory)
    {
        return chatHistory.Select(
                message => new Message
                {
                    Role = message.Role == AuthorRole.Assistant ? RoleType.Assistant : RoleType.User,
                    Content = message.Items
                        .Select(
                            item => item switch
                            {
                                TextContent textContent => new global::Anthropic.SDK.Messaging.TextContent { Text = textContent.Text },
                                ImageContent imageContent => new global::Anthropic.SDK.Messaging.ImageContent
                                {
                                    Source = new ImageSource
                                    {
                                        Data = imageContent.Data.HasValue ? Convert.ToBase64String(imageContent.Data.Value.ToArray()) : null,
                                        Url = imageContent.Uri?.ToString(),
                                        MediaType = imageContent.MimeType,
                                        Type = imageContent.Data.HasValue ? SourceType.base64 : SourceType.url
                                    }
                                },
                                FunctionCallContent functionCallContent => new ToolUseContent()
                                {
                                    Name = (!string.IsNullOrEmpty(functionCallContent.PluginName) ? functionCallContent.PluginName + "-" : null) + functionCallContent.FunctionName,
                                    Id = functionCallContent.Id,
                                    Input = JsonSerializer.SerializeToNode(functionCallContent.Arguments)
                                },
                                FunctionResultContent functionResultContent => new ToolResultContent()
                                {
                                    Content = [new global::Anthropic.SDK.Messaging.TextContent { Text = functionResultContent.Result?.ToString() }],
                                    ToolUseId = functionResultContent.CallId
                                },
                                _ => (ContentBase?) null
                            }
                        )
                        .Where(x => x != null)
                        .ToList()
                }
            )
            .ToList();
    }

    private ToolCallingConfig GetFunctionCallingConfiguration(Kernel? kernel, AnthropicPromptExecutionSettings executionSettings, ChatHistory chatHistory)
    {
        if (executionSettings.FunctionChoiceBehavior is null)
        {
            return new ToolCallingConfig(Tools: null, Choice: null, Config: null, AutoInvoke: false);
        }

        var config = executionSettings.FunctionChoiceBehavior.GetConfiguration(
            new FunctionChoiceBehaviorConfigurationContext(chatHistory)
            {
                Kernel = kernel
            }
        );

        IList<Tool>? tools = null;
        ToolChoice? toolChoice = null;
        var autoInvoke = kernel is not null && config.AutoInvoke;

        if (config.Functions is { Count: > 0 } functions)
        {
            if (config.Choice == FunctionChoice.Auto || config.Choice == FunctionChoice.None)
            {
                toolChoice = new ToolChoice { Type = ToolChoiceType.Auto };
            }
            else if (config.Choice == FunctionChoice.Required)
            {
                toolChoice = new ToolChoice { Type = ToolChoiceType.Any };
            }
            else
            {
                throw new NotSupportedException($"Unsupported function choice '{config.Choice}'.");
            }

            tools = [];

            foreach (var function in functions)
            {
                tools.Add(
                    new Tool(
                        new Function(
                            (!string.IsNullOrEmpty(function.Metadata.PluginName) ? function.Metadata.PluginName + "-" : null) + function.Metadata.Name,
                            function.Metadata.Description,
                            FunctionParameters.CreateSchema(function)
                        )
                    )
                );
            }
        }

        return new ToolCallingConfig(
            Tools: tools,
            Choice: toolChoice,
            Config: config,
            AutoInvoke: autoInvoke
        );
    }

    private static bool IsRequestableTool(IList<Tool>? tools, FunctionCallContent functionCallContent)
    {
        for (var i = 0; i < tools?.Count; i++)
        {
            var functionName = (!string.IsNullOrEmpty(functionCallContent.PluginName) ? functionCallContent.PluginName + "-" : null) + functionCallContent.FunctionName;

            if (string.Equals(tools[i].Function.Name, functionName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}