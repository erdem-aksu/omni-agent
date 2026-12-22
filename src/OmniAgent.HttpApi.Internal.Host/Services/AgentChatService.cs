using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.Hubs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace OmniAgent.Services;

/// <summary>
/// The agent side of a chat: sends work to a connected agent and forwards its output to the user interface host.
/// </summary>
public class AgentChatService : ISingletonDependency
{
    private readonly IHubContext<AgentHub> _hubContext;
    private readonly AgentConnectionManager _connectionManager;
    private readonly IDistributedEventBus _eventBus;
    private readonly AgentChatStreamBatcher _streamBatcher;

    public AgentChatService(
        IHubContext<AgentHub> hubContext,
        AgentConnectionManager connectionManager,
        IDistributedEventBus eventBus,
        AgentChatStreamBatcher streamBatcher)
    {
        _hubContext = hubContext;
        _connectionManager = connectionManager;
        _eventBus = eventBus;
        _streamBatcher = streamBatcher;
    }

    public bool IsAgentOnline(Guid agentId) => _connectionManager.GetConnectionId(agentId) != null;

    public async Task SendChatMessageAsync(
        Guid agentId,
        Guid sessionId,
        string message,
        IReadOnlyList<ChatHistoryEntry>? history,
        AgentChatAttachmentEto? attachment)
    {
        var connectionId = _connectionManager.GetConnectionId(agentId);

        if (connectionId == null)
        {
            await PublishEventAsync(AgentChatEventType.AgentOffline, agentId, sessionId.ToString(), null);

            return;
        }

        var client = _hubContext.Clients.Client(connectionId);

        // An empty history is sent too, so that the agent drops what it was seeded with before.
        if (history != null)
        {
            await client.SendAsync("SeedChatHistory", sessionId.ToString(), JsonSerializer.Serialize(history));
        }

        if (attachment != null)
        {
            // The agent echoes this value back over the size-limited hub, so it gets the message id and the hub loads the content.
            await client.SendAsync(
                "ReceiveChatAttachment",
                attachment.MessageId.ToString(),
                attachment.FileName,
                attachment.ContentType,
                sessionId.ToString()
            );
        }
        else
        {
            await client.SendAsync("ReceiveChatMessage", message, sessionId.ToString());
        }
    }

    public async Task CancelChatMessageAsync(Guid sessionId, Guid agentId)
    {
        var connectionId = _connectionManager.GetConnectionId(agentId);

        if (connectionId != null)
        {
            await _hubContext.Clients.Client(connectionId).SendAsync("CancelChatMessage", sessionId.ToString());
        }
    }

    public async Task ClearChatSessionAsync(Guid sessionId, Guid agentId)
    {
        var connectionId = _connectionManager.GetConnectionId(agentId);

        if (connectionId != null)
        {
            await _hubContext.Clients.Client(connectionId).SendAsync("ClearChatSession", sessionId.ToString());
        }
    }

    public Task NotifyAgentConnectedAsync(Guid agentId, Guid userId) =>
        _eventBus.PublishAsync(
            new AgentPresenceEto
            {
                AgentId = agentId,
                UserId = userId,
                IsConnected = true
            }
        );

    public Task NotifyAgentDisconnectedAsync(Guid agentId, Guid? userId) =>
        _eventBus.PublishAsync(
            new AgentPresenceEto
            {
                AgentId = agentId,
                UserId = userId,
                IsConnected = false
            }
        );

    public Task NotifyPendingActionAsync(Guid sessionId) =>
        PublishEventAsync(AgentChatEventType.PendingAction, Guid.Empty, sessionId.ToString(), null);

    public Task NotifyActivityAsync(AgentActivityDto activity) =>
        _eventBus.PublishAsync(new AgentActivityChangedEto { Activity = activity });

    public Task SendChatResponseToUserAsync(Guid agentId, string response, string sessionId) =>
        PublishEventAsync(AgentChatEventType.ChatResponse, agentId, sessionId, response);

    public Task SendChatStreamChunkToUserAsync(Guid agentId, string chunk, string sessionId) =>
        _streamBatcher.AppendAsync(agentId, sessionId, chunk);

    public Task SendChatStreamEndToUserAsync(Guid agentId, string sessionId) =>
        _streamBatcher.CompleteAsync(agentId, sessionId);

    public Task SendImageResponseToUserAsync(Guid agentId, string imageData, string sessionId) =>
        PublishEventAsync(AgentChatEventType.ImageResponse, agentId, sessionId, imageData);

    public Task SendTypingIndicatorToUserAsync(Guid agentId, string sessionId) =>
        PublishEventAsync(AgentChatEventType.TypingIndicator, agentId, sessionId, null);

    public Task SendImageGenerationStatusToUserAsync(Guid agentId, string status, string sessionId) =>
        PublishEventAsync(AgentChatEventType.ImageGenerationStatus, agentId, sessionId, status);

    public Task SendToolActivityToUserAsync(Guid agentId, string sessionId, string payloadJson) =>
        PublishEventAsync(AgentChatEventType.ToolActivity, agentId, sessionId, payloadJson);

    private Task PublishEventAsync(AgentChatEventType type, Guid agentId, string sessionId, string? content) =>
        _eventBus.PublishAsync(
            new AgentChatEventEto
            {
                Type = type,
                AgentId = agentId,
                SessionId = sessionId,
                Content = content
            }
        );
}