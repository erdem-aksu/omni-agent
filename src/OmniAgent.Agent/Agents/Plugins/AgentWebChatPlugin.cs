using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.SemanticKernel;
using OmniAgent.Chats;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

[Dependency(ReplaceServices = true)]
public class AgentWebChatPlugin : BaseAgentPlugin, IAgentWebChatPlugin, IAgentEventSourcePlugin
{
    private HubConnection? _hubConnection;

    private readonly ConcurrentDictionary<string, List<ChatHistoryEntry>> _seededHistories = new();

    [KernelFunction("SendMessage")]
    [HasSideEffects]
    [Description("Send a message to a chat session")]
    public async Task<string> SendMessageAsync(string sessionId, string message)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            var delivered = await _hubConnection.InvokeAsync<bool>("SendChatResponse", agentId, message, sessionId);

            return delivered ? "Message sent successfully" : "Failed to send message: chat session is not connected";
        }
        catch (Exception ex)
        {
            return $"Failed to send message: {ex.Message}";
        }
    }

    [KernelFunction("SendTypingIndicator")]
    [Description("Send a typing indicator to a user session")]
    public async Task<string> SendTypingIndicatorAsync(string sessionId)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            await _hubConnection.SendAsync("SendTypingIndicator", agentId, sessionId);
            return "Typing indicator sent";
        }
        catch (Exception ex)
        {
            return $"Failed to send typing indicator: {ex.Message}";
        }
    }

    [KernelFunction("SendImageResponse")]
    [HasSideEffects]
    [Description("Send an image response to a chat session")]
    public async Task<string> SendImageResponseAsync(string sessionId, string imageUrl)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            await _hubConnection.SendAsync("SendImageResponse", agentId, imageUrl, sessionId);
            return "Image response sent successfully";
        }
        catch (Exception ex)
        {
            return $"Failed to send image response: {ex.Message}";
        }
    }

    [KernelFunction("SendImageGenerationStatus")]
    [Description("Send image generation status to a chat session")]
    public async Task<string> SendImageGenerationStatusAsync(string sessionId, string status)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            await _hubConnection.SendAsync("SendImageGenerationStatus", agentId, status, sessionId);
            return "Image generation status sent";
        }
        catch (Exception ex)
        {
            return $"Failed to send image generation status: {ex.Message}";
        }
    }

    [KernelFunction("SendStreamChunk")]
    [Description("Send one chunk of a streaming reply to a chat session")]
    public async Task<string> SendStreamChunkAsync(string sessionId, string chunk)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            var delivered = await _hubConnection.InvokeAsync<bool>("SendChatStreamChunk", agentId, chunk, sessionId);

            return delivered ? "Stream chunk sent" : "Failed to send stream chunk: chat session is not connected";
        }
        catch (Exception ex)
        {
            return $"Failed to send stream chunk: {ex.Message}";
        }
    }

    [KernelFunction("SendStreamEnd")]
    [Description("Finish a streaming reply to a chat session")]
    public async Task<string> SendStreamEndAsync(string sessionId)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            var delivered = await _hubConnection.InvokeAsync<bool>("SendChatStreamEnd", agentId, sessionId);

            return delivered ? "Stream ended" : "Failed to end stream: chat session is not connected";
        }
        catch (Exception ex)
        {
            return $"Failed to send stream end: {ex.Message}";
        }
    }

    public async Task<string> SendToolActivityAsync(string sessionId, string toolCallId, string payloadJson)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return "Chat connection not available";
        }

        try
        {
            var agentId = Kernel.Data.TryGetValue("AgentId", out var agentIdObj) && agentIdObj is Guid id
                ? id.ToString()
                : throw new InvalidOperationException("Agent ID not found in kernel data");

            await _hubConnection.SendAsync("SendToolActivity", agentId, sessionId, payloadJson);
            return "Tool activity sent";
        }
        catch (Exception ex)
        {
            return $"Failed to send tool activity: {ex.Message}";
        }
    }

    public async Task SaveHistorySummaryAsync(string sessionId, string summary, Guid lastMessageId)
    {
        sessionId = ResolveSessionId(sessionId);

        if (_hubConnection is not { State: HubConnectionState.Connected }
            || !Kernel.Data.TryGetValue("AgentId", out var agentIdObj)
            || agentIdObj is not Guid agentId)
        {
            return;
        }

        try
        {
            await _hubConnection.SendAsync("SaveChatSummary", agentId.ToString(), sessionId, summary, lastMessageId);
        }
        catch
        {
            // ignore
        }
    }

    public Task<IReadOnlyList<ChatHistoryEntry>> GetSeededHistoryAsync(string sessionId)
    {
        IReadOnlyList<ChatHistoryEntry> history = _seededHistories.TryGetValue(ResolveSessionId(sessionId), out var messages)
            ? messages.ToList()
            : [];

        return Task.FromResult(history);
    }

    // The next queued message was seeded before this reply existed, so the finished turn is added to its history.
    public void AddToSeededHistory(string sessionId, string message, string reply) =>
        _seededHistories.AddOrUpdate(
            ResolveSessionId(sessionId),
            _ => AppendTurn([], message, reply),
            (_, history) => AppendTurn(history, message, reply)
        );

    private static List<ChatHistoryEntry> AppendTurn(List<ChatHistoryEntry> history, string message, string reply)
    {
        var result = history.ToList();
        var userText = $"User: {message}";

        if (result.All(x => x.Text != userText))
        {
            result.Add(new ChatHistoryEntry(Guid.Empty, userText));
        }

        if (!result.Any(x => x.Text.StartsWith("Assistant", StringComparison.Ordinal) && x.Text.EndsWith(reply, StringComparison.Ordinal)))
        {
            result.Add(new ChatHistoryEntry(Guid.Empty, $"Assistant: {reply}"));
        }

        return result;
    }

    private static string ResolveSessionId(string? sessionId)
    {
        var current = ChatExecutionContext.Current?.SessionId;

        return !string.IsNullOrWhiteSpace(current) && Guid.TryParse(current, out _) ? current : sessionId ?? string.Empty;
    }

    public Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        if (eventPublisher is AgentHubEventPublisher agentHubPublisher)
        {
            _hubConnection = agentHubPublisher.GetHubConnection();
        }

        if (_hubConnection == null)
        {
            return Task.CompletedTask;
        }

        _hubConnection.On<string>(
            "ClearChatSession",
            async sessionId =>
            {
                try
                {
                    _seededHistories.TryRemove(sessionId, out _);

                    if (GetChatHistoryPlugin() is { } chatHistoryPlugin)
                    {
                        await chatHistoryPlugin.ClearHistoryAsync(sessionId);
                    }
                }
                catch
                {
                    // ignore
                }
            }
        );

        _hubConnection.On<string, string>(
            "SeedChatHistory",
            async (sessionId, historyJson) =>
            {
                try
                {
                    var messages = JsonSerializer.Deserialize<List<ChatHistoryEntry>>(historyJson);

                    if (messages is not { Count: > 0 })
                    {
                        _seededHistories.TryRemove(sessionId, out _);
                        return;
                    }

                    _seededHistories[sessionId] = messages;

                    if (GetChatHistoryPlugin() is not { } chatHistoryPlugin)
                    {
                        return;
                    }

                    await chatHistoryPlugin.ClearHistoryAsync(sessionId);

                    foreach (var message in messages)
                    {
                        await chatHistoryPlugin.AddMessageAsync(sessionId, message.Text);
                    }
                }
                catch
                {
                    // ignore
                }
            }
        );

        return Task.CompletedTask;
    }

    private IAgentChatHistoryPlugin? GetChatHistoryPlugin()
    {
        if (Kernel.Data.TryGetValue("Plugins", out var pluginsObj)
            && pluginsObj is List<IAgentKernelPlugin> plugins
            && plugins.FirstOrDefault(p => p is IAgentChatHistoryPlugin) is IAgentChatHistoryPlugin chatHistoryPlugin)
        {
            return chatHistoryPlugin;
        }

        return null;
    }

    public Task StopListeningAsync(CancellationToken cancellationToken)
    {
        _hubConnection = null;

        return Task.CompletedTask;
    }
}