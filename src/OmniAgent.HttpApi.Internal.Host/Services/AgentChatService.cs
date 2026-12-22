using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.Hubs;
using OmniAgent.Localization;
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
    private readonly AgentActivityRegistry _activityRegistry;
    private readonly AutomationDispatchSignal _dispatchSignal;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<AgentChatService> _logger;

    public AgentChatService(
        IHubContext<AgentHub> hubContext,
        AgentConnectionManager connectionManager,
        IDistributedEventBus eventBus,
        AgentChatStreamBatcher streamBatcher,
        AgentActivityRegistry activityRegistry,
        AutomationDispatchSignal dispatchSignal,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<AgentChatService> logger)
    {
        _hubContext = hubContext;
        _connectionManager = connectionManager;
        _eventBus = eventBus;
        _streamBatcher = streamBatcher;
        _activityRegistry = activityRegistry;
        _dispatchSignal = dispatchSignal;
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    public bool IsAgentOnline(Guid agentId) => _connectionManager.GetConnectionId(agentId) != null;

    public async Task SendChatMessageAsync(
        Guid agentId,
        Guid sessionId,
        string message,
        Guid? messageId,
        IReadOnlyList<ChatHistoryEntry>? history,
        IReadOnlyList<AgentChatAttachmentEto> attachments)
    {
        var connectionId = _connectionManager.GetConnectionId(agentId);

        // A message that reaches an offline agent stays undelivered, so it is sent again when the agent reconnects.
        if (connectionId == null)
        {
            await PublishEventAsync(AgentChatEventType.AgentOffline, agentId, sessionId.ToString(), null);

            return;
        }

        using var scope = _serviceScopeFactory.CreateScope();

        var messageIds = attachments.Select(x => x.MessageId).ToList();

        if (messageId is { } id)
        {
            messageIds.Add(id);
        }

        await scope.ServiceProvider.GetRequiredService<ChatHistoryService>().MarkDeliveredAsync(sessionId, messageIds);

        // An empty history is sent too, so that the agent drops what it was seeded with before.
        if (history != null)
        {
            await _hubContext.Clients.Client(connectionId)
                .SendAsync("SeedChatHistory", sessionId.ToString(), JsonSerializer.Serialize(history));
        }

        // An older agent reads only the first attachment of a run, so it gets a run for each of them.
        IEnumerable<IReadOnlyList<AgentChatAttachmentEto>> runs =
            attachments.Count > 1 && !_connectionManager.SupportsMultipleAttachments(agentId)
                ? attachments.Chunk(1)
                : [attachments];

        foreach (var runAttachments in runs)
        {
            var messageText = string.IsNullOrWhiteSpace(message)
                ? string.Join(' ', runAttachments.Select(GetAttachmentText))
                : message;

            if (!await TryStartChatRunAsync(scope.ServiceProvider, connectionId, agentId, sessionId, messageText, runAttachments))
            {
                var localizer = scope.ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();

                await SendChatResponseToUserAsync(agentId, localizer["ChatRunStartFailed"], sessionId.ToString());

                return;
            }

            await ReportChatActivityAsync(agentId, sessionId, AgentActivityState.Chatting, messageText);
            _dispatchSignal.Notify();
            message = string.Empty;
        }
    }

    private static string GetAttachmentText(AgentChatAttachmentEto attachment) =>
        attachment.ContentType == nameof(ChatMessageContentType.Image)
            ? $"[image: {attachment.FileName}]"
            : $"[file: {attachment.FileName}]";

    private async Task<bool> TryStartChatRunAsync(
        IServiceProvider serviceProvider,
        string connectionId,
        Guid agentId,
        Guid sessionId,
        string message,
        IReadOnlyList<AgentChatAttachmentEto> attachments)
    {
        if (_connectionManager.GetUserAndAgentId(connectionId)?.UserId is not { } userId)
        {
            return false;
        }

        try
        {
            var eventData = new Dictionary<string, string?>
            {
                ["SessionId"] = sessionId.ToString(),
                ["MessageText"] = message
            };

            var historyService = serviceProvider.GetRequiredService<ChatHistoryService>();

            foreach (var (index, attachment) in attachments.Index())
            {
                eventData[ChatAttachmentEventKeys.At(ChatAttachmentEventKeys.Data, index)] =
                    await historyService.GetAttachmentAsync(sessionId, agentId, attachment.MessageId) ?? attachment.MessageId.ToString();
                eventData[ChatAttachmentEventKeys.At(ChatAttachmentEventKeys.Name, index)] = attachment.FileName;
                eventData[ChatAttachmentEventKeys.At(ChatAttachmentEventKeys.ContentType, index)] = attachment.ContentType;
            }

            return await serviceProvider.GetRequiredService<IAutomationRunStarter>()
                .StartChatAsync(
                    new ChatRunStartInput
                    {
                        AgentId = agentId,
                        OwnerUserId = userId,
                        ChatSessionId = sessionId,
                        EventData = eventData
                    }
                ) != null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Starting a chat run for agent {AgentId} failed", agentId);

            return false;
        }
    }

    public async Task CancelChatMessageAsync(Guid sessionId, Guid agentId)
    {
        using var scope = _serviceScopeFactory.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IAutomationRunCanceller>()
            .CancelChatSessionRunsAsync(sessionId, agentId);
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

    public Task ReportActivityAsync(AgentActivityDto activity)
    {
        _activityRegistry.Report(activity);

        return _eventBus.PublishAsync(new AgentActivityChangedEto { Activity = activity });
    }

    // The agent's periodic heartbeat must not replace a chat run that the server started; it only keeps the run fresh.
    public async Task ReportAgentActivityAsync(AgentActivityDto activity)
    {
        if (activity.State != AgentActivityState.Chatting
            && _activityRegistry.Get(activity.AgentId) is { State: AgentActivityState.Chatting, ChatSessionId: { } sessionId } chatActivity)
        {
            using var scope = _serviceScopeFactory.CreateScope();

            // A run can end without its step ending, for example when it is stopped while still queued.
            if (await scope.ServiceProvider.GetRequiredService<ChatHistoryService>().HasOpenRunAsync(sessionId, activity.AgentId))
            {
                chatActivity.LastSeenUtc = DateTime.UtcNow;

                return;
            }
        }

        await ReportActivityAsync(activity);
    }

    public async Task ReportChatActivityAsync(
        Guid agentId,
        Guid sessionId,
        AgentActivityState state,
        string? detail = null)
    {
        try
        {
            await ReportActivityAsync(
                new AgentActivityDto
                {
                    AgentId = agentId,
                    State = state,
                    Title = state == AgentActivityState.Chatting ? "Chat" : null,
                    Detail = detail,
                    ChatSessionId = sessionId
                }
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to report the chat activity of agent {AgentId}", agentId);
        }
    }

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