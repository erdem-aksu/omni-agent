using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Chats;

namespace OmniAgent.Agents.Plugins;

public class NullAgentWebChatPlugin : BaseAgentPlugin, IAgentWebChatPlugin, IAgentEventSourcePlugin
{
    public async Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    public async Task StopListeningAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }

    [KernelFunction("SendMessage")]
    [Description("Send a message to a chat session")]
    public Task<string> SendMessageAsync(string sessionId, string message)
    {
        throw new NotImplementedException();
    }

    [KernelFunction("SendTypingIndicator")]
    [Description("Send a typing indicator to a user session")]
    public Task<string> SendTypingIndicatorAsync(string sessionId)
    {
        throw new NotImplementedException();
    }

    [KernelFunction("SendImageResponse")]
    [Description("Send an image response to a chat session")]
    public Task<string> SendImageResponseAsync(string sessionId, string imageUrl)
    {
        throw new NotImplementedException();
    }

    [KernelFunction("SendImageGenerationStatus")]
    [Description("Send image generation status to a chat session")]
    public Task<string> SendImageGenerationStatusAsync(string sessionId, string status)
    {
        throw new NotImplementedException();
    }

    [KernelFunction("SendStreamChunk")]
    [Description("Send one chunk of a streaming reply to a chat session")]
    public Task<string> SendStreamChunkAsync(string sessionId, string chunk)
    {
        throw new NotImplementedException();
    }

    [KernelFunction("SendStreamEnd")]
    [Description("Finish a streaming reply to a chat session")]
    public Task<string> SendStreamEndAsync(string sessionId)
    {
        throw new NotImplementedException();
    }

    public Task<string> SendToolActivityAsync(string sessionId, string toolCallId, string payloadJson)
    {
        throw new NotImplementedException();
    }

    public void AddToSeededHistory(string sessionId, string message, string reply)
    {
    }

    public Task SaveHistorySummaryAsync(string sessionId, string summary, Guid lastMessageId) => Task.CompletedTask;

    public Task<IReadOnlyList<ChatHistoryEntry>> GetSeededHistoryAsync(string sessionId) =>
        Task.FromResult<IReadOnlyList<ChatHistoryEntry>>([]);
}