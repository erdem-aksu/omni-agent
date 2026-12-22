using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Chats;

public class ChatHistoryService : ITransientDependency
{
    private const string SummaryPrefix = "User: [Summary of the earlier conversation]";
    private const int MaxToolTextLength = 500;

    private readonly IRepository<ChatSession, Guid> _sessionRepository;
    private readonly IRepository<ChatSessionMessage, Guid> _messageRepository;
    private readonly IRepository<ChatSessionParticipant, Guid> _participantRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AutomationRun, Guid> _runRepository;

    public ChatHistoryService(
        IRepository<ChatSession, Guid> sessionRepository,
        IRepository<ChatSessionMessage, Guid> messageRepository,
        IRepository<ChatSessionParticipant, Guid> participantRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<AutomationRun, Guid> runRepository)
    {
        _sessionRepository = sessionRepository;
        _messageRepository = messageRepository;
        _participantRepository = participantRepository;
        _agentRepository = agentRepository;
        _runRepository = runRepository;
    }

    /// <summary>
    /// Returns the summary and every message after it, or null when there is no such session.
    /// </summary>
    [UnitOfWork]
    public virtual async Task<List<ChatHistoryEntry>?> GetAsync(Guid sessionId, Guid? beforeMessageId)
    {
        var session = await _sessionRepository.FindAsync(sessionId, includeDetails: false);

        if (session == null)
        {
            return null;
        }

        var query = (await _messageRepository.GetQueryableAsync())
            .Where(x => x.ChatSessionId == sessionId && x.Role != ChatMessageRole.System);

        if (session.SummarizedUntil is { } summarizedUntil)
        {
            query = query.Where(x => x.CreationTime > summarizedUntil);
        }

        if (beforeMessageId is { } messageId && await _messageRepository.FindAsync(messageId) is { } before)
        {
            query = query.Where(x => x.CreationTime < before.CreationTime);
        }

        var messages = await _messageRepository.AsyncExecuter.ToListAsync(
            query.OrderBy(x => x.CreationTime)
                .Select(
                    x => new
                    {
                        x.Id,
                        x.AgentId,
                        x.Role,
                        x.ContentType,
                        x.FileName,
                        // Attachments are stored as data URLs, which the history never repeats.
                        Content = x.ContentType == ChatMessageContentType.Image || x.ContentType == ChatMessageContentType.File
                            ? string.Empty
                            : x.Content
                    }
                )
        );

        var agentNames = await GetAgentNamesAsync(session, messages.Select(x => x.AgentId));
        var history = new List<ChatHistoryEntry>();

        if (!string.IsNullOrEmpty(session.Summary))
        {
            history.Add(new ChatHistoryEntry(Guid.Empty, $"{SummaryPrefix}\n{session.Summary}"));
        }

        foreach (var message in messages)
        {
            var text = message.ContentType switch
            {
                ChatMessageContentType.Image => "[image]",
                ChatMessageContentType.File => $"[file: {message.FileName}]",
                ChatMessageContentType.ToolActivity => FormatToolActivity(message.Content),
                _ => message.Content
            };

            if (text == null)
            {
                continue;
            }

            var prefix = message.Role == ChatMessageRole.User
                ? "User"
                : message.AgentId is { } agentId && agentNames.TryGetValue(agentId, out var name)
                    ? $"Assistant ({name})"
                    : "Assistant";

            history.Add(new ChatHistoryEntry(message.Id, $"{prefix}: {text}"));
        }

        return history;
    }

    /// <summary>
    /// Returns the data URL of an attachment, or null when the session has no such attachment or the agent is not part of it.
    /// </summary>
    [UnitOfWork]
    public virtual async Task<string?> GetAttachmentAsync(Guid sessionId, Guid agentId, Guid messageId)
    {
        var session = await _sessionRepository.FindAsync(sessionId, includeDetails: false);

        if (session == null || !await IsSessionAgentAsync(session, agentId))
        {
            return null;
        }

        var message = await _messageRepository.FindAsync(
            x => x.Id == messageId
                 && x.ChatSessionId == sessionId
                 && (x.ContentType == ChatMessageContentType.Image || x.ContentType == ChatMessageContentType.File)
        );

        return message?.Content;
    }

    [UnitOfWork]
    public virtual async Task SaveSummaryAsync(Guid sessionId, Guid agentId, string summary, Guid lastMessageId)
    {
        var session = await _sessionRepository.FindAsync(sessionId, includeDetails: false);

        if (session == null || string.IsNullOrWhiteSpace(summary) || !await IsSessionAgentAsync(session, agentId))
        {
            return;
        }

        var lastMessage = await _messageRepository.FindAsync(x => x.Id == lastMessageId && x.ChatSessionId == sessionId);

        if (lastMessage == null)
        {
            return;
        }

        var until = lastMessage.CreationTime;

        // Agents of the same session may finish out of order, so the summary only moves forward.
        await (await _sessionRepository.GetQueryableAsync())
            .Where(x => x.Id == sessionId && (x.SummarizedUntil == null || x.SummarizedUntil < until))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Summary, summary)
                    .SetProperty(x => x.SummarizedUntil, until)
            );
    }

    [UnitOfWork]
    public virtual async Task MarkDeliveredAsync(Guid sessionId, List<Guid> messageIds)
    {
        await (await _messageRepository.GetQueryableAsync())
            .Where(x => x.ChatSessionId == sessionId && messageIds.Contains(x.Id) && x.DeliveredAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.DeliveredAt, DateTime.UtcNow));
    }

    [UnitOfWork]
    public virtual Task<bool> HasOpenRunAsync(Guid sessionId, Guid agentId) =>
        _runRepository.AnyAsync(
            x => x.ChatSessionId == sessionId
                 && x.Steps.Any(s => s.TargetAgentId == agentId)
                 && (x.Status == AutomationRunStatus.Pending
                     || x.Status == AutomationRunStatus.Running
                     || x.Status == AutomationRunStatus.Waiting)
        );

    private async Task<bool> IsSessionAgentAsync(ChatSession session, Guid agentId) =>
        session.AgentId == agentId
        || await _participantRepository.AnyAsync(x => x.ChatSessionId == session.Id && x.AgentId == agentId);

    private async Task<Dictionary<Guid, string>> GetAgentNamesAsync(ChatSession session, IEnumerable<Guid?> agentIds)
    {
        if (session.Mode != ChatSessionMode.Multi)
        {
            return [];
        }

        var ids = agentIds.OfType<Guid>().Distinct().ToList();

        return (await _agentRepository.AsyncExecuter.ToListAsync(
                (await _agentRepository.GetQueryableAsync())
                .Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, x.Name })
            ))
            .ToDictionary(x => x.Id, x => x.Name);
    }

    private static string? FormatToolActivity(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;
            var title = GetString(root, "title") ?? "Tool";

            return title == ChatActivityTitles.HistorySummarized
                ? null
                : $"[Earlier tool call {title} {Shorten(GetString(root, "detail"))} finished with {GetString(root, "status")}. "
                  + $"Output: {Shorten(GetString(root, "resultPreview"))}]";
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetString(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Shorten(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "(none)" : value.Length <= MaxToolTextLength ? value : $"{value[..MaxToolTextLength]}...";
}