using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Chats;
using OmniAgent.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;

namespace OmniAgent.Blazor.Services;

/// <summary>
/// The user interface side of a chat: keeps the open session connections and publishes commands for the agent host.
/// </summary>
public class ChatService : ISingletonDependency, IDisposable
{
    private readonly IDistributedEventBus _eventBus;
    private readonly AgentActivityRegistry _activityRegistry;
    private readonly IAgentPresenceStore _presenceStore;
    private readonly ILogger<ChatService> _logger;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly Dictionary<string, ChatConnection> _sessions = new();
    private readonly ConcurrentDictionary<string, StringBuilder> _unseenStreams = new();
    private readonly Dictionary<string, long> _lastStreamSequences = new();
    private readonly object _streamSequenceLock = new();
    private readonly object _lockObject = new();
    private readonly AbpAsyncTimer _sessionCleanupTimer;
    private readonly TimeSpan _sessionTimeout = TimeSpan.FromHours(2);

    public ChatService(
        IDistributedEventBus eventBus,
        AbpAsyncTimer sessionCleanupTimer,
        AgentActivityRegistry activityRegistry,
        IAgentPresenceStore presenceStore,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<ChatService> logger)
    {
        _eventBus = eventBus;
        _activityRegistry = activityRegistry;
        _presenceStore = presenceStore;
        _logger = logger;
        _serviceScopeFactory = serviceScopeFactory;
        _sessionCleanupTimer = sessionCleanupTimer;
        activityRegistry.Updated += activity => AgentActivityUpdated?.Invoke(activity);

        _sessionCleanupTimer.Period = 30 * 60 * 1000;
        _sessionCleanupTimer.Elapsed = CleanupExpiredSessionsAsync;
        _sessionCleanupTimer.Start();
    }

    public event Action<Guid>? AgentConnected;

    public event Action<AgentActivityDto>? AgentActivityUpdated;

    public event Action<Guid>? AgentDisconnected;

    public void NotifyAgentConnected(Guid agentId) => AgentConnected?.Invoke(agentId);

    public void NotifyAgentDisconnected(Guid agentId) => AgentDisconnected?.Invoke(agentId);

    public Task<AgentPresenceStatus> GetAgentPresenceAsync(Guid agentId) => _presenceStore.GetStatusAsync(agentId);

    public async Task<bool> IsAgentOnlineAsync(Guid agentId) =>
        await GetAgentPresenceAsync(agentId) == AgentPresenceStatus.Online;

    public Guid RegisterSessionConnection(
        Guid sessionId,
        Guid agentId,
        Func<string, string, Task> onChatResponse,
        Func<string, string, Task> onImageResponse,
        Func<string, Task> onTypingIndicator,
        Func<string, string, Task> onImageGenerationStatus,
        Func<string, string, Task>? onChatStreamChunk = null,
        Func<string, Task>? onChatStreamEnd = null,
        Func<string, string, Task>? onToolActivity = null,
        Func<string, Task>? onPendingAction = null,
        Func<string, Task>? onAgentOffline = null)
    {
        var registrationId = Guid.NewGuid();
        var connection = new ChatConnection
        {
            RegistrationId = registrationId,
            SessionId = sessionId,
            AgentId = agentId,
            OnChatResponse = onChatResponse,
            OnImageResponse = onImageResponse,
            OnTypingIndicator = onTypingIndicator,
            OnImageGenerationStatus = onImageGenerationStatus,
            OnChatStreamChunk = onChatStreamChunk ?? ((_, _) => Task.CompletedTask),
            OnChatStreamEnd = onChatStreamEnd ?? (_ => Task.CompletedTask),
            OnToolActivity = onToolActivity ?? ((_, _) => Task.CompletedTask),
            OnPendingAction = onPendingAction ?? (_ => Task.CompletedTask),
            OnAgentOffline = onAgentOffline ?? (_ => Task.CompletedTask)
        };

        lock (_lockObject)
        {
            _sessions[GetKey(sessionId, agentId)] = connection;
        }

        return registrationId;
    }

    public void UnregisterSessionConnection(Guid sessionId, Guid agentId, Guid registrationId)
    {
        lock (_lockObject)
        {
            var key = GetKey(sessionId, agentId);

            if (_sessions.TryGetValue(key, out var connection)
                && connection.RegistrationId == registrationId)
            {
                _sessions.Remove(key);
            }
        }
    }

    public bool IsRegistered(Guid sessionId, Guid agentId, Guid registrationId)
    {
        lock (_lockObject)
        {
            return _sessions.TryGetValue(GetKey(sessionId, agentId), out var connection)
                   && connection.RegistrationId == registrationId;
        }
    }

    public async Task<bool> SendChatMessageToSessionAsync(
        Guid sessionId,
        Guid agentId,
        string message,
        Guid? historyBeforeMessageId = null,
        List<AgentChatAttachmentEto>? attachments = null)
    {
        ChatConnection? connection;

        lock (_lockObject)
        {
            if (!_sessions.TryGetValue(GetKey(sessionId, agentId), out connection))
            {
                return false;
            }

            if (DateTime.UtcNow - connection.LastActivity > _sessionTimeout)
            {
                _sessions.Remove(GetKey(sessionId, agentId));
                return false;
            }

            connection.LastActivity = DateTime.UtcNow;
        }

        if (!await IsAgentOnlineAsync(agentId))
        {
            return false;
        }

        if (!await IsAgentUsableInSessionAsync(connection.SessionId, connection.AgentId))
        {
            return false;
        }

        await PublishCommandAsync(
            AgentChatCommandType.SendSessionMessage,
            agentId,
            sessionId,
            message,
            historyBeforeMessageId,
            attachments
        );

        return true;
    }

    public async Task<bool> SendChatMessageDirectToAgentAsync(
        Guid agentId,
        Guid sessionId,
        string message,
        Guid? historyBeforeMessageId = null,
        List<AgentChatAttachmentEto>? attachments = null)
    {
        if (!await IsAgentOnlineAsync(agentId))
        {
            return false;
        }

        await PublishCommandAsync(
            AgentChatCommandType.SendDirectMessage,
            agentId,
            sessionId,
            message,
            historyBeforeMessageId,
            attachments
        );

        return true;
    }

    public async Task<bool> CancelChatMessageToSessionAsync(Guid sessionId, Guid agentId)
    {
        if (!await IsAgentOnlineAsync(agentId))
        {
            return false;
        }

        await PublishCommandAsync(AgentChatCommandType.CancelMessage, agentId, sessionId);

        return true;
    }

    public Task ClearAgentChatSessionAsync(Guid sessionId, Guid agentId) =>
        PublishCommandAsync(AgentChatCommandType.ClearSession, agentId, sessionId);

    public async Task<bool> SendChatResponseToUser(string agentId, string response, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            return await PersistUnseenAsync(agentId, sessionId, ChatMessageContentType.Text, response);
        }

        await connection.OnChatResponse(agentId, response);

        return true;
    }

    public async Task<bool> SendChatStreamChunkToUser(string agentId, string chunk, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            _unseenStreams.GetOrAdd($"{sessionId}:{agentId}", _ => new StringBuilder()).Append(chunk);

            return true;
        }

        await connection.OnChatStreamChunk(agentId, chunk);

        return true;
    }

    public async Task<bool> SendChatStreamEndToUser(string agentId, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            return !_unseenStreams.TryRemove($"{sessionId}:{agentId}", out var buffered)
                   || await PersistUnseenAsync(agentId, sessionId, ChatMessageContentType.Text, buffered.ToString());
        }

        _unseenStreams.TryRemove($"{sessionId}:{agentId}", out _);

        await connection.OnChatStreamEnd(agentId);

        return true;
    }

    public async Task<bool> SendToolActivityToUser(string agentId, string sessionId, string payloadJson)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            using var document = JsonDocument.Parse(payloadJson);

            return !document.RootElement.TryGetProperty("status", out var status)
                   || status.GetString() is "running" or "awaiting_approval"
                   || await PersistUnseenAsync(agentId, sessionId, ChatMessageContentType.ToolActivity, payloadJson);
        }

        await connection.OnToolActivity(agentId, payloadJson);

        return true;
    }

    public async Task NotifyPendingActionAsync(Guid sessionId)
    {
        List<ChatConnection> connections;

        lock (_lockObject)
        {
            connections = _sessions.Values.Where(x => x.SessionId == sessionId).ToList();
        }

        foreach (var connection in connections)
        {
            try
            {
                await connection.OnPendingAction(sessionId.ToString());
            }
            catch
            {
                // ignore
            }
        }
    }

    public async Task<bool> SendImageResponseToUser(string agentId, string imageData, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            return await PersistUnseenAsync(agentId, sessionId, ChatMessageContentType.Image, imageData);
        }

        await connection.OnImageResponse(agentId, imageData);

        return true;
    }

    public async Task<bool> SendTypingIndicatorToUser(string agentId, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            _logger.LogWarning("Dropping typing indicator: no registered session connection for agent {AgentId} session {SessionId}", agentId, sessionId);
            return false;
        }

        await connection.OnTypingIndicator(agentId);

        return true;
    }

    public async Task<bool> SendImageGenerationStatusToUser(string agentId, string status, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            _logger.LogWarning("Dropping image generation status: no registered session connection for agent {AgentId} session {SessionId}", agentId, sessionId);
            return false;
        }

        await connection.OnImageGenerationStatus(agentId, status);

        return true;
    }

    public async Task HandlePresenceAsync(AgentPresenceEto presence)
    {
        if (presence.IsConnected)
        {
            NotifyAgentConnected(presence.AgentId);
            return;
        }

        // Another connection of the same agent may still be alive on another host.
        if (await IsAgentOnlineAsync(presence.AgentId))
        {
            return;
        }

        _activityRegistry.Remove(presence.AgentId);
        NotifyAgentDisconnected(presence.AgentId);
    }

    public Task HandleAgentEventAsync(AgentChatEventEto agentEvent)
    {
        if (agentEvent is { Sequence: > 0, Type: AgentChatEventType.ChatStreamChunk or AgentChatEventType.ChatStreamEnd }
            && !AcceptStreamSequence(agentEvent))
        {
            return Task.CompletedTask;
        }

        return agentEvent.Type switch
        {
            AgentChatEventType.ChatResponse => SendChatResponseToUser(agentEvent.AgentId.ToString(), agentEvent.Content ?? string.Empty, agentEvent.SessionId),
            AgentChatEventType.ChatStreamChunk => SendChatStreamChunkToUser(agentEvent.AgentId.ToString(), agentEvent.Content ?? string.Empty, agentEvent.SessionId),
            AgentChatEventType.ChatStreamEnd => SendChatStreamEndToUser(agentEvent.AgentId.ToString(), agentEvent.SessionId),
            AgentChatEventType.ImageResponse => SendImageResponseToUser(agentEvent.AgentId.ToString(), agentEvent.Content ?? string.Empty, agentEvent.SessionId),
            AgentChatEventType.TypingIndicator => SendTypingIndicatorToUser(agentEvent.AgentId.ToString(), agentEvent.SessionId),
            AgentChatEventType.ImageGenerationStatus => SendImageGenerationStatusToUser(agentEvent.AgentId.ToString(), agentEvent.Content ?? string.Empty, agentEvent.SessionId),
            AgentChatEventType.ToolActivity => SendToolActivityToUser(agentEvent.AgentId.ToString(), agentEvent.SessionId, agentEvent.Content ?? "{}"),
            AgentChatEventType.PendingAction => Guid.TryParse(agentEvent.SessionId, out var sessionId) ? NotifyPendingActionAsync(sessionId) : Task.CompletedTask,
            AgentChatEventType.AgentOffline => NotifyAgentOfflineAsync(agentEvent.AgentId.ToString(), agentEvent.SessionId),
            _ => Task.CompletedTask
        };
    }

    private async Task NotifyAgentOfflineAsync(string agentId, string sessionId)
    {
        var connection = GetConnection(agentId, sessionId);

        if (connection == null)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var localizer = scope.ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();

            await PersistUnseenAsync(agentId, sessionId, ChatMessageContentType.Text, localizer["ChatMessageNotDelivered"]);

            return;
        }

        await connection.OnAgentOffline(agentId);
    }

    // A redelivered or reordered stream event must not append its text twice or after the stream ended.
    private bool AcceptStreamSequence(AgentChatEventEto agentEvent)
    {
        var key = $"{agentEvent.SessionId}:{agentEvent.AgentId}";

        lock (_streamSequenceLock)
        {
            if (_lastStreamSequences.TryGetValue(key, out var last) && agentEvent.Sequence <= last)
            {
                return false;
            }

            _lastStreamSequences[key] = agentEvent.Sequence;

            return true;
        }
    }

    private Task PublishCommandAsync(
        AgentChatCommandType type,
        Guid agentId,
        Guid sessionId,
        string? message = null,
        Guid? historyBeforeMessageId = null,
        List<AgentChatAttachmentEto>? attachments = null) =>
        _eventBus.PublishAsync(
            new AgentChatCommandEto
            {
                Type = type,
                AgentId = agentId,
                SessionId = sessionId,
                Message = message,
                HistoryBeforeMessageId = historyBeforeMessageId,
                Attachments = attachments ?? []
            }
        );

    private static string GetKey(Guid sessionId, Guid agentId) => $"{sessionId:N}:{agentId:N}";

    private async Task<bool> IsAgentUsableInSessionAsync(Guid sessionId, Guid agentId)
    {
        using var scope = _serviceScopeFactory.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ChatSessionAgentAccessChecker>()
            .IsAgentUsableInSessionAsync(sessionId, agentId);
    }

    private async Task<bool> PersistUnseenAsync(string agentId, string sessionId, ChatMessageContentType contentType, string content)
    {
        if (!Guid.TryParse(sessionId, out var sessionGuid) || !Guid.TryParse(agentId, out var agentGuid))
        {
            return false;
        }

        try
        {
            using var scope = _serviceScopeFactory.CreateScope();

            var saved = await scope.ServiceProvider.GetRequiredService<ChatAgentMessageWriter>()
                .AppendAsync(sessionGuid, agentGuid, contentType, content);

            if (!saved)
            {
                _logger.LogWarning("Dropping chat message: agent {AgentId} does not belong to session {SessionId}", agentId, sessionId);
            }

            return saved;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save chat message for agent {AgentId} session {SessionId}", agentId, sessionId);

            return false;
        }
    }

    private ChatConnection? GetConnection(string agentId, string sessionId)
    {
        if (!Guid.TryParse(sessionId, out var sessionGuid) || !Guid.TryParse(agentId, out var agentGuid))
        {
            return null;
        }

        lock (_lockObject)
        {
            if (!_sessions.TryGetValue(GetKey(sessionGuid, agentGuid), out var connection))
            {
                return null;
            }

            connection.LastActivity = DateTime.UtcNow;

            return connection;
        }
    }

    private Task CleanupExpiredSessionsAsync(AbpAsyncTimer timer)
    {
        lock (_lockObject)
        {
            var expiredKeys = _sessions
                .Where(x => DateTime.UtcNow - x.Value.LastActivity > _sessionTimeout)
                .Select(x => x.Key)
                .ToList();

            foreach (var key in expiredKeys)
            {
                _sessions.Remove(key);
            }
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _sessionCleanupTimer.Stop();
    }

    private class ChatConnection
    {
        public Guid RegistrationId { get; set; }

        public Guid SessionId { get; set; }

        public Guid AgentId { get; set; }

        public DateTime LastActivity { get; set; } = DateTime.UtcNow;

        public Func<string, string, Task> OnChatResponse { get; set; } = null!;

        public Func<string, string, Task> OnImageResponse { get; set; } = null!;

        public Func<string, Task> OnTypingIndicator { get; set; } = null!;

        public Func<string, string, Task> OnImageGenerationStatus { get; set; } = null!;

        public Func<string, string, Task> OnChatStreamChunk { get; set; } = null!;

        public Func<string, Task> OnChatStreamEnd { get; set; } = null!;

        public Func<string, string, Task> OnToolActivity { get; set; } = null!;

        public Func<string, Task> OnPendingAction { get; set; } = null!;

        public Func<string, Task> OnAgentOffline { get; set; } = null!;
    }
}