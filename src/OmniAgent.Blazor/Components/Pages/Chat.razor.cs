using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Helpers;
using OmniAgent.Blazor.Services;
using OmniAgent.Chats;
using OmniAgent.Extensions;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;

namespace OmniAgent.Blazor.Components.Pages;

public partial class Chat : OmniAgentComponentBase, IAsyncDisposable
{
    [Inject]
    private ChatService ChatService { get; set; } = null!;

    [Inject]
    private ChatRateLimitService RateLimitService { get; set; } = null!;

    [Inject]
    private MarkdownHelper MarkdownHelper { get; set; } = null!;

    [Inject]
    private IHttpContextAccessor HttpContextAccessor { get; set; } = null!;

    [Inject]
    private IChatSessionAppService ChatSessionAppService { get; set; } = null!;

    [Inject]
    private IChatPendingActionAppService ChatPendingActionAppService { get; set; } = null!;

    [Inject]
    private IApprovalAppService ApprovalAppService { get; set; } = null!;

    [Inject]
    private ICurrentPrincipalAccessor CurrentPrincipalAccessor { get; set; } = null!;

    [Inject]
    private AgentActivityRegistry AgentActivityRegistry { get; set; } = null!;

    [Parameter]
    public Guid? CurrentSessionId { get; set; }

    private List<ChatSessionListDto> Sessions { get; set; } = [];

    private bool _hasMoreSessions;

    private bool _isLoadingSessions;

    private List<ChatableAgentDto> ChatableAgents { get; set; } = [];

    private ChatSessionDto? ActiveSession { get; set; }

    private List<UiChatMessage> ChatMessages { get; set; } = [];

    private string CurrentMessage { get; set; } = string.Empty;

    private ChatSessionListRequestDto SessionFilter { get; } = new();

    private void OnChatSearchChanged(string? value) =>
        ComponentDebouncer.Debounce(300, () => InvokeAsync(() => ApplySessionSearchAsync(value ?? string.Empty)));

    private bool IsLoading { get; set; } = true;

    private string? ErrorMessage { get; set; }

    private ChatRateLimitService.RateLimitInfo? RateLimitInfo { get; set; }

    private bool IsRateLimited { get; set; }

    private bool _isSidebarOpen;

    private bool _disposed;

    private Guid? _circuitUserId;

    private ClaimsPrincipal? _circuitPrincipal;

    private bool _pendingScroll;

    private bool _pendingScrollForce;

    private Guid? _loadedSessionId;

    private bool _isFlushingPending;

    private CancellationTokenSource? _statusTimerCts;

    private readonly Dictionary<(Guid SessionId, Guid AgentId), Guid> _registrations = [];

    private readonly Dictionary<(Guid SessionId, Guid AgentId), string> _streamBuffers = [];

    private readonly Dictionary<(Guid SessionId, Guid AgentId), UiChatMessage> _streamingMessages = [];

    private readonly Dictionary<(Guid SessionId, Guid AgentId), string> _imageStatuses = [];

    private readonly Dictionary<Guid, HashSet<Guid>> _typingBySession = [];

    private readonly Dictionary<(Guid SessionId, Guid AgentId), CancellationTokenSource> _typingTimeouts = [];

    private readonly Dictionary<Guid, SynthesisState> _syntheses = [];

    private readonly Dictionary<Guid, List<ChatPendingActionDto>> _pendingActionsBySession = [];

    private readonly Dictionary<Guid, AgentActivityDto> _agentActivities = [];

    private readonly HashSet<Guid> _busyPendingActions = [];
    private readonly HashSet<Guid> _expandedPendingActions = [];

    private readonly HashSet<Guid> _decidingApprovals = [];

    private readonly Dictionary<Guid, string?> _approvalAnswers = [];

    private List<ApprovalRequestDto> _pendingApprovals = [];


    private readonly List<PendingAttachment> _attachments = [];

    private const string ToolStatusRunning = "running";
    private const string ToolStatusAwaitingApproval = "awaiting_approval";
    private const int MaxMessageLength = 8000;
    private const int MaxTitleLength = 60;
    private const int MaxHistoryMessages = 50;
    private const int MaxHistoryToolTextLength = 500;
    private const int MaxAttachments = 5;
    private const int MaxAttachmentMegabytes = 10;
    private const long MaxAttachmentBytes = MaxAttachmentMegabytes * 1024L * 1024L;
    private const int SynthesisTimeoutSeconds = 120;

    private class SynthesisState
    {
        public Guid CoordinatorAgentId { get; set; }

        public string OriginalText { get; set; } = string.Empty;

        public HashSet<Guid> ExpectedAgentIds { get; set; } = [];

        public List<(Guid AgentId, string Content)> Collected { get; set; } = [];

        public CancellationTokenSource TimeoutCts { get; set; } = new();
    }

    public class UiChatMessage
    {
        public Guid Id { get; set; }

        public Guid? AgentId { get; set; }

        public ChatMessageRole Role { get; set; }

        public ChatMessageContentType ContentType { get; set; }

        public string Content { get; set; } = string.Empty;

        public string? FileName { get; set; }

        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        public bool IsStreaming { get; set; }

        public bool IsPending { get; set; }

        public MarkupString? HtmlContent { get; set; }

        public string? ToolCallId { get; set; }

        public string? ToolTitle { get; set; }

        public string? ToolDetail { get; set; }

        public string? ToolStatus { get; set; }

        public string? ToolResultPreview { get; set; }

        public long? ToolDurationMs { get; set; }

        public bool IsFromUser => Role == ChatMessageRole.User;
    }

    public class PendingAttachment
    {
        public ChatMessageContentType ContentType { get; set; }

        public string FileName { get; set; } = string.Empty;

        public string DataUrl { get; set; } = string.Empty;
    }

    private bool IsAgentTyping =>
        ActiveSession != null
        && _typingBySession.TryGetValue(ActiveSession.Id, out var typingAgents)
        && typingAgents.Count > 0;

    private string? ImageGenerationStatus =>
        ActiveSession == null
            ? null
            : _imageStatuses.FirstOrDefault(x => x.Key.Item1 == ActiveSession.Id).Value;

    private UiChatMessage? CurrentStreamingMessage =>
        ActiveSession == null
            ? null
            : _streamingMessages.FirstOrDefault(x => x.Key.Item1 == ActiveSession.Id).Value;

    private List<ChatableAgentDto> RunningChatableAgents =>
        ChatableAgents.Where(x => x.Status == AgentStatus.Running).ToList();

    private AgentStatus? ActiveAgentStatus =>
        ActiveSession == null
            ? null
            : ChatableAgents.FirstOrDefault(x => x.Id == ActiveSession.AgentId)?.Status;

    private AgentPresenceStatus ActiveAgentPresence { get; set; } = AgentPresenceStatus.Unknown;

    private UiChatMessage? LastUserMessage => ChatMessages.LastOrDefault(x => x.IsFromUser);

    private List<IGrouping<string, ChatSessionListDto>> SessionGroups =>
        Sessions
            .GroupBy(x => x.AgentName)
            .ToList();

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _circuitUserId = CurrentUser.Id;
            _circuitPrincipal = CurrentPrincipalAccessor.Principal;

            ChatableAgents = await ChatSessionAppService.GetChatableAgentsAsync();

            foreach (var agent in ChatableAgents)
            {
                var activity = AgentActivityRegistry.Get(agent.Id);

                if (activity != null)
                {
                    _agentActivities[agent.Id] = activity;
                }
            }

            await LoadSessionsPageAsync(0);

            foreach (var registration in await ChatSessionAppService.GetRegistrationsAsync())
            {
                foreach (var agentId in registration.AgentIds)
                {
                    EnsureRegistered(registration.SessionId, agentId);
                }
            }

            ChatService.AgentConnected += OnAgentConnected;
            ChatService.AgentDisconnected += OnAgentDisconnected;
            ChatService.AgentActivityUpdated += OnAgentActivityUpdated;

            await FlushPendingMessagesAsync();

            await UpdateRateLimitInfo();

            IsLoading = false;
            StartStatusRefreshTimer();

            if (CurrentSessionId.HasValue)
            {
                await LoadSessionAsync(CurrentSessionId.Value);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = L["ChatInitializationError"];
            IsLoading = false;
            await HandleErrorAsync(ex);
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (IsLoading || !string.IsNullOrEmpty(ErrorMessage) || _disposed)
        {
            return;
        }

        if (CurrentSessionId.HasValue && CurrentSessionId.Value != _loadedSessionId)
        {
            await LoadSessionAsync(CurrentSessionId.Value);
        }
        else if (!CurrentSessionId.HasValue && _loadedSessionId.HasValue)
        {
            _loadedSessionId = null;
            ActiveSession = null;
            ActiveAgentPresence = AgentPresenceStatus.Unknown;
            ChatMessages = [];
            _pendingApprovals = [];
            _attachments.Clear();
        }
    }

    private async Task LoadSessionAsync(Guid sessionId)
    {
        try
        {
            var session = await ChatSessionAppService.GetAsync(sessionId);

            ActiveSession = session;
            _loadedSessionId = sessionId;
            _pendingApprovals = [];
            ActiveAgentPresence = await ChatService.GetAgentPresenceAsync(session.AgentId);

            EnsureRegistered(session.Id, session.AgentId);

            foreach (var participantId in session.ParticipantAgentIds)
            {
                EnsureRegistered(session.Id, participantId);
            }

            ChatMessages = session.Messages.Select(ToUiMessage).ToList();
            await RefreshPendingActionsAsync(session.Id);
            await RefreshPendingApprovalsAsync(session.Id);
            _attachments.Clear();
            _isSidebarOpen = false;

            var listItem = Sessions.FirstOrDefault(x => x.Id == session.Id);
            if (listItem != null)
            {
                listItem.Title = session.Title;
                listItem.AgentName = session.AgentName;
                listItem.LastMessageAt = session.LastMessageAt;
                listItem.Mode = session.Mode;
                listItem.SynthesizeWithCoordinator = session.SynthesizeWithCoordinator;
                listItem.ParticipantAgentIds = session.ParticipantAgentIds;
            }

            var bufferedPair = _streamBuffers.FirstOrDefault(x => x.Key.Item1 == sessionId);
            if (bufferedPair.Value is { Length: > 0 })
            {
                var streamingMessage = new UiChatMessage
                {
                    Role = ChatMessageRole.Assistant,
                    AgentId = bufferedPair.Key.Item2,
                    ContentType = ChatMessageContentType.Text,
                    Content = bufferedPair.Value,
                    Timestamp = DateTime.UtcNow,
                    IsStreaming = true,
                    HtmlContent = MarkdownHelper.ConvertToHtmlForStreaming(bufferedPair.Value)
                };
                _streamingMessages[bufferedPair.Key] = streamingMessage;
                ChatMessages.Add(streamingMessage);
            }

            await InvokeAsync(StateHasChanged);
            await ScrollChatToBottom(force: true);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            NavigationManager.NavigateTo("/chat");
        }
    }

    private async Task LoadSessionsPageAsync(int pageIndex)
    {
        var search = SessionFilter.Search;

        SessionFilter.PageIndex = pageIndex;

        var page = await ChatSessionAppService.GetPagedListAsync(SessionFilter);

        if (search != SessionFilter.Search)
        {
            return;
        }

        if (pageIndex == 0)
        {
            Sessions = [.. page.Items];
        }
        else
        {
            Sessions.AddRange(page.Items);
        }

        _hasMoreSessions = page.HasNextPage;
    }

    private async Task ApplySessionSearchAsync(string search)
    {
        SessionFilter.Search = search;

        try
        {
            await LoadSessionsPageAsync(0);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        StateHasChanged();
    }

    private async Task LoadMoreSessionsAsync()
    {
        if (_isLoadingSessions)
        {
            return;
        }

        _isLoadingSessions = true;

        try
        {
            await LoadSessionsPageAsync(SessionFilter.PageIndex + 1);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            _isLoadingSessions = false;
        }
    }

    private Task SelectSessionAsync(ChatSessionListDto session)
    {
        _isSidebarOpen = false;
        NavigationManager.NavigateTo($"/chat/{session.Id.ToString()}");

        return Task.CompletedTask;
    }

    private async Task CreateSessionAsync(ChatableAgentDto agent)
    {
        try
        {
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            await LoadSessionsPageAsync(0);

            EnsureRegistered(session.Id, session.AgentId);
            NavigationManager.NavigateTo($"/chat/{session.Id.ToString()}");
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task OpenMultiAgentDialogAsync()
    {
        var result = await AppDialogService.OpenAsync<ChatCreateMultiAgentDialog>(
            L["ChatNewMultiAgentChat"],
            new Dictionary<string, object?>
            {
                { nameof(ChatCreateMultiAgentDialog.Agents), RunningChatableAgents }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        if (result is Guid sessionId && sessionId != Guid.Empty)
        {
            try
            {
                await LoadSessionsPageAsync(0);

                NavigationManager.NavigateTo($"/chat/{sessionId.ToString()}");
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);
            }
        }
    }

    private async Task RenameSessionAsync(ChatSessionListDto session)
    {
        var title = await AppDialogService.OpenAsync<ChatRenameDialog>(
            L["RenameChat"],
            new Dictionary<string, object?>
            {
                { nameof(ChatRenameDialog.Title), GetSessionTitle(session) }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        ) as string;

        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        try
        {
            var renamed = await ChatSessionAppService.RenameAsync(new RenameChatSessionDto
            {
                Id = session.Id,
                Title = title.Trim()
            });

            session.Title = renamed.Title;

            if (ActiveSession?.Id == session.Id)
            {
                ActiveSession.Title = renamed.Title;
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task DeleteSessionAsync(ChatSessionListDto session)
    {
        if (!await Message.Confirm(L["DeleteConfirmationMessage", GetSessionTitle(session)]))
        {
            return;
        }

        try
        {
            foreach (var agentId in GetSessionAgentIds(session))
            {
                try
                {
                    await ChatService.ClearAgentChatSessionAsync(session.Id, agentId);
                }
                catch
                {
                    // ignore
                }
            }

            await ChatSessionAppService.DeleteAsync(session.Id);

            CancelSynthesis(session.Id);
            UnregisterSession(session.Id);
            _pendingActionsBySession.Remove(session.Id);
            Sessions.Remove(session);

            if (ActiveSession?.Id == session.Id)
            {
                ActiveSession = null;
                ActiveAgentPresence = AgentPresenceStatus.Unknown;
                _loadedSessionId = null;
                ChatMessages = [];
                _attachments.Clear();
                NavigationManager.NavigateTo("/chat");
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task UpdateRateLimitInfo()
    {
        try
        {
            RateLimitInfo = await RateLimitService.GetRateLimitInfoAsync(HttpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown");
            IsRateLimited = (RateLimitInfo.MaxRequestsPerMinute > 0 && RateLimitInfo.AvailableRequestsThisMinute <= 0) ||
                            (RateLimitInfo.MaxRequestsPerHour > 0 && RateLimitInfo.AvailableRequestsThisHour <= 0);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task SendChatMessage()
    {
        if (ActiveSession == null || _disposed)
        {
            return;
        }

        var session = ActiveSession;
        var message = CurrentMessage.Trim();
        var attachments = _attachments.ToList();

        if ((string.IsNullOrWhiteSpace(message) && attachments.Count == 0) || CurrentStreamingMessage != null)
        {
            return;
        }

        if (message.Length > MaxMessageLength)
        {
            await Message.Error(L["MessageTooLong", MaxMessageLength]);
            return;
        }

        var isAllowed = await RateLimitService.IsRequestAllowedAsync(
            HttpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown"
        );
        if (!isAllowed)
        {
            await Message.Error(L["ChatRateLimitExceeded"]);
            await UpdateRateLimitInfo();
            return;
        }

        var sessionId = session.Id;
        var (targets, isExplicitTarget) = ResolveTargetsEx(session, message);
        var useSynthesis = ShouldSynthesize(session, message, isExplicitTarget);
        var participants = session.ParticipantAgentIds.Where(x => x != session.AgentId).Distinct().ToList();
        var effectiveTargets = useSynthesis && participants.Count > 0 ? participants : targets;
        var targetAgentId = effectiveTargets.Count == 1 ? effectiveTargets[0] : (Guid?) null;
        var history = BuildHistoryFromUi(null);

        CurrentMessage = string.Empty;
        _attachments.Clear();

        ChatSessionMessageDto? savedTextMessage = null;

        try
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                savedTextMessage = await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
                {
                    ChatSessionId = sessionId,
                    AgentId = targetAgentId,
                    Role = ChatMessageRole.User,
                    ContentType = ChatMessageContentType.Text,
                    Content = message
                });
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            return;
        }

        var savedAttachments = new List<ChatSessionMessageDto>();

        foreach (var attachment in attachments)
        {
            try
            {
                var savedAttachment = await ChatSessionAppService.AppendMessageAsync(new AppendChatSessionMessageDto
                {
                    ChatSessionId = sessionId,
                    AgentId = targetAgentId,
                    Role = ChatMessageRole.User,
                    ContentType = attachment.ContentType,
                    Content = attachment.DataUrl,
                    FileName = attachment.FileName
                });

                savedAttachments.Add(savedAttachment);
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);
            }
        }

        if (savedTextMessage != null)
        {
            ChatMessages.Add(ToUiMessage(savedTextMessage));
            TouchSession(sessionId, savedTextMessage.CreationTime, message);
        }

        foreach (var savedAttachment in savedAttachments)
        {
            ChatMessages.Add(ToUiMessage(savedAttachment));
            TouchSession(sessionId, savedAttachment.CreationTime, null);
        }

        await InvokeAsync(StateHasChanged);
        await ScrollChatToBottom(force: true);
        await UpdateRateLimitInfo();

        var anySent = false;

        if (savedTextMessage != null)
        {
            if (useSynthesis && participants.Count > 0)
            {
                anySent = await DeliverWithSynthesisAsync(session, message, savedTextMessage.Id, history) || anySent;
            }
            else
            {
                anySent = (await DeliverToTargetsAsync(sessionId, targets, savedTextMessage.Id, message, history, null)).Count > 0 || anySent;
            }
        }

        foreach (var savedAttachment in savedAttachments)
        {
            var payload = new AgentChatAttachmentEto
            {
                DataUrl = savedAttachment.Content,
                FileName = savedAttachment.FileName ?? string.Empty,
                ContentType = savedAttachment.ContentType.ToString()
            };

            anySent = (await DeliverToTargetsAsync(sessionId, effectiveTargets, savedAttachment.Id, string.Empty, history, payload)).Count > 0 || anySent;
        }

        if (!anySent)
        {
            await Message.Warn(L["ChatMessageQueued"]);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task<HashSet<Guid>> DeliverToTargetsAsync(
        Guid sessionId,
        List<Guid> targets,
        Guid messageId,
        string message,
        List<string> history,
        AgentChatAttachmentEto? attachment)
    {
        var sentTargets = new HashSet<Guid>();

        foreach (var targetAgentId in targets)
        {
            EnsureRegistered(sessionId, targetAgentId);

            try
            {
                if (await ChatService.SendChatMessageToSessionAsync(sessionId, targetAgentId, message, history, attachment))
                {
                    sentTargets.Add(targetAgentId);
                    SetTyping(sessionId, targetAgentId);
                }
            }
            catch
            {
                // ignore
            }
        }

        if (sentTargets.Count > 0)
        {
            await MarkDeliveredUiAsync(messageId);
        }

        return sentTargets;
    }

    private async Task<bool> DeliverWithSynthesisAsync(
        ChatSessionDto session,
        string text,
        Guid messageId,
        List<string> history)
    {
        var participants = session.ParticipantAgentIds
            .Where(x => x != session.AgentId)
            .Distinct()
            .ToList();

        if (participants.Count == 0)
        {
            var sentTargets = await DeliverToTargetsAsync(session.Id, [session.AgentId], messageId, text, history, null);

            return sentTargets.Count > 0;
        }

        var sentToParticipants = await DeliverToTargetsAsync(session.Id, participants, messageId, text, history, null);

        if (sentToParticipants.Count == 0)
        {
            return false;
        }

        CancelSynthesis(session.Id);

        var state = new SynthesisState
        {
            CoordinatorAgentId = session.AgentId,
            OriginalText = text,
            ExpectedAgentIds = new HashSet<Guid>(sentToParticipants),
            TimeoutCts = new CancellationTokenSource()
        };

        _syntheses[session.Id] = state;
        _ = SynthesisTimeoutAsync(session.Id, state.TimeoutCts.Token);

        return true;
    }

    private void CancelSynthesis(Guid sessionId)
    {
        if (_syntheses.Remove(sessionId, out var state))
        {
            state.TimeoutCts.Cancel();
            state.TimeoutCts.Dispose();
        }
    }

    private async Task SynthesisTimeoutAsync(Guid sessionId, CancellationToken token)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(SynthesisTimeoutSeconds), token);

            await InvokeAsync(async () =>
            {
                if (_syntheses.ContainsKey(sessionId))
                {
                    await CompleteSynthesisAsync(sessionId);
                }
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task CollectSynthesisReplyAsync(Guid sessionId, Guid agentId, string content)
    {
        if (!_syntheses.TryGetValue(sessionId, out var state)
            || agentId == state.CoordinatorAgentId
            || state.Collected.Any(x => x.AgentId == agentId))
        {
            return;
        }

        state.ExpectedAgentIds.Remove(agentId);
        state.Collected.Add((agentId, content));

        if (state.ExpectedAgentIds.Count == 0)
        {
            await CompleteSynthesisAsync(sessionId);
        }
    }

    private async Task CompleteSynthesisAsync(Guid sessionId)
    {
        if (!_syntheses.Remove(sessionId, out var state))
        {
            return;
        }

        state.TimeoutCts.Cancel();
        state.TimeoutCts.Dispose();

        try
        {
            var session = await ChatSessionAppService.GetAsync(sessionId);
            var history = BuildHistoryFromDto(session.Messages, DateTime.MaxValue, true);
            var answers = string.Join("\n\n", state.Collected.Select(x => $"[{GetAgentName(x.AgentId)}]: {x.Content}"));
            var synthesisPrompt =
                $"Original user question:\n{state.OriginalText}\n\nAnswers from agents:\n{answers}\n\n" +
                "Synthesize a single final answer for the user based on these answers. If the answers conflict, note the disagreement. Answer directly as your reply to the user.";

            EnsureRegistered(sessionId, state.CoordinatorAgentId);

            if (await ChatService.SendChatMessageToSessionAsync(sessionId, state.CoordinatorAgentId, synthesisPrompt, history, null))
            {
                SetTyping(sessionId, state.CoordinatorAgentId);
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task MarkDeliveredUiAsync(Guid messageId)
    {
        try
        {
            await ChatSessionAppService.MarkMessageDeliveredAsync(messageId);
        }
        catch
        {
            // ignore
            return;
        }

        var uiMessage = ChatMessages.FirstOrDefault(x => x.Id == messageId);

        if (uiMessage != null)
        {
            uiMessage.IsPending = false;
        }
    }

    private async Task RetryMessageAsync(UiChatMessage message)
    {
        if (ActiveSession == null || IsAgentTyping || CurrentStreamingMessage != null || !message.IsFromUser)
        {
            return;
        }

        var isAllowed = await RateLimitService.IsRequestAllowedAsync(
            HttpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown"
        );
        if (!isAllowed)
        {
            await Message.Error(L["ChatRateLimitExceeded"]);
            await UpdateRateLimitInfo();
            return;
        }

        var session = ActiveSession;
        var history = BuildHistoryFromUi(message.Id);
        bool messageSent;

        if (message.ContentType == ChatMessageContentType.Text)
        {
            var (targets, isExplicitTarget) = ResolveTargetsEx(session, message.Content);

            messageSent = ShouldSynthesize(session, message.Content, isExplicitTarget)
                ? await DeliverWithSynthesisAsync(session, message.Content, message.Id, history)
                : (await DeliverToTargetsAsync(session.Id, targets, message.Id, message.Content, history, null)).Count > 0;
        }
        else
        {
            var attachment = new AgentChatAttachmentEto
            {
                DataUrl = message.Content,
                FileName = message.FileName ?? string.Empty,
                ContentType = message.ContentType.ToString()
            };

            messageSent = (await DeliverToTargetsAsync(
                session.Id,
                [message.AgentId ?? session.AgentId],
                message.Id,
                string.Empty,
                history,
                attachment
            )).Count > 0;
        }

        if (!messageSent)
        {
            await Message.Warn(L["ChatMessageQueued"]);
        }

        await InvokeAsync(StateHasChanged);
        await ScrollChatToBottom(force: true);
        await UpdateRateLimitInfo();
    }

    private async Task CopyMessageAsync(UiChatMessage message)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("navigator.clipboard.writeText", message.Content);
            await Notify.Success(L["CopiedToClipboard"]);
        }
        catch
        {
            // ignore
        }
    }

    private async Task StopGenerationAsync()
    {
        if (ActiveSession == null)
        {
            return;
        }

        var sessionId = ActiveSession.Id;
        var targets = new HashSet<Guid>();

        if (_typingBySession.TryGetValue(sessionId, out var typingAgents))
        {
            foreach (var agentId in typingAgents)
            {
                targets.Add(agentId);
            }
        }

        foreach (var pair in _streamingMessages.Keys.Where(x => x.Item1 == sessionId))
        {
            targets.Add(pair.Item2);
        }

        if (targets.Count == 0)
        {
            targets.Add(ActiveSession.AgentId);
        }

        foreach (var targetAgentId in targets)
        {
            try
            {
                await ChatService.CancelChatMessageToSessionAsync(sessionId, targetAgentId);
            }
            catch
            {
                // ignore
            }
        }

        await InvokeAsync(async () =>
        {
            foreach (var targetAgentId in targets)
            {
                await FinalizeStreamingAsync(sessionId, targetAgentId);
            }

            ClearSessionTyping(sessionId);
        });
    }

    private async Task OnAttachmentSelected(InputFileChangeEventArgs e)
    {
        try
        {
            foreach (var file in e.GetMultipleFiles(MaxAttachments))
            {
                if (_attachments.Count >= MaxAttachments)
                {
                    await Message.Error(L["ChatAttachmentsMaxCount", MaxAttachments]);
                    break;
                }

                if (file.Size > MaxAttachmentBytes)
                {
                    await Message.Error(L["ChatAttachmentTooLarge", MaxAttachmentMegabytes]);
                    continue;
                }

                await using var stream = file.OpenReadStream(MaxAttachmentBytes);
                using var memoryStream = new MemoryStream();
                await stream.CopyToAsync(memoryStream);

                var isImage = file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

                _attachments.Add(new PendingAttachment
                {
                    ContentType = isImage ? ChatMessageContentType.Image : ChatMessageContentType.File,
                    FileName = file.Name,
                    DataUrl = $"data:{file.ContentType};base64,{Convert.ToBase64String(memoryStream.ToArray())}"
                });
            }

            await InvokeAsync(StateHasChanged);
        }
        catch
        {
            // ignore
            await Notify.Error(L["FileUploadFailed"]);
        }
    }

    private void RemoveAttachment(PendingAttachment attachment) => _attachments.Remove(attachment);

    private List<Guid> GetSessionAgentIds(ChatSessionDto session) =>
        [session.AgentId, .. session.ParticipantAgentIds];

    private List<Guid> GetSessionAgentIds(ChatSessionListDto session) =>
        [session.AgentId, .. session.ParticipantAgentIds];

    private List<Guid> ResolveTargets(ChatSessionDto session, string text) =>
        ResolveTargetsEx(session, text).Targets;

    private (List<Guid> Targets, bool IsExplicit) ResolveTargetsEx(ChatSessionDto session, string text)
    {
        var agentIds = GetSessionAgentIds(session).Distinct().ToList();

        if (string.IsNullOrWhiteSpace(text))
        {
            return ([session.AgentId], false);
        }

        if (text.Contains("@all", StringComparison.OrdinalIgnoreCase))
        {
            return (agentIds, true);
        }

        var namedAgents = agentIds
            .Select(id => (Id: id, Name: GetAgentName(session, id)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .OrderByDescending(x => x.Name.Length)
            .ToList();

        var targets = new List<Guid>();
        var remainingText = text;

        foreach (var agent in namedAgents)
        {
            var mention = $"@{agent.Name}";

            if (remainingText.Contains(mention, StringComparison.OrdinalIgnoreCase) && !targets.Contains(agent.Id))
            {
                targets.Add(agent.Id);
                remainingText = remainingText.Replace(mention, string.Empty, StringComparison.OrdinalIgnoreCase);
            }
        }

        return targets.Count > 0 ? (targets, true) : ([session.AgentId], false);
    }

    private static bool ShouldSynthesize(ChatSessionDto session, string text, bool isExplicit) =>
        session.Mode == ChatSessionMode.Multi
        && session.SynthesizeWithCoordinator
        && !isExplicit
        && !string.IsNullOrWhiteSpace(text);

    private string GetAgentName(ChatSessionDto session, Guid agentId)
    {
        if (agentId == session.AgentId)
        {
            return session.AgentName;
        }

        return ChatableAgents.FirstOrDefault(x => x.Id == agentId)?.Name ?? string.Empty;
    }

    private string GetAgentName(Guid? agentId)
    {
        if (agentId == null)
        {
            return string.Empty;
        }

        if (ActiveSession != null && agentId.Value == ActiveSession.AgentId)
        {
            return ActiveSession.AgentName;
        }

        return ChatableAgents.FirstOrDefault(x => x.Id == agentId.Value)?.Name ?? string.Empty;
    }

    private List<string> BuildHistoryFromUi(Guid? excludeMessageId)
    {
        var includeAgentNames = ActiveSession?.Mode == ChatSessionMode.Multi;

        return ChatMessages
            .Where(x => x.Id != Guid.Empty
                        && x.Id != excludeMessageId
                        && x.Role != ChatMessageRole.System
                        && x.ToolStatus is not (ToolStatusRunning or ToolStatusAwaitingApproval))
            .TakeLast(MaxHistoryMessages)
            .Select(x => FormatHistoryMessage(
                x.Role,
                x.ContentType,
                x.ContentType == ChatMessageContentType.ToolActivity
                    ? FormatToolHistory(x.ToolTitle, x.ToolDetail, x.ToolStatus, x.ToolResultPreview)
                    : x.Content,
                includeAgentNames ? GetAgentName(x.AgentId) : null))
            .ToList();
    }

    private List<string> BuildHistoryFromDto(IEnumerable<ChatSessionMessageDto> messages, DateTime before, bool includeAgentNames = false)
    {
        return messages
            .Where(x => x.CreationTime < before && x.Role != ChatMessageRole.System)
            .TakeLast(MaxHistoryMessages)
            .Select(x => FormatHistoryMessage(
                x.Role,
                x.ContentType,
                x.ContentType == ChatMessageContentType.ToolActivity ? FormatToolHistory(x.Content) : x.Content,
                x.FileName,
                includeAgentNames ? GetAgentName(x.AgentId) : null))
            .ToList();
    }

    private static string FormatToolHistory(string payloadJson)
    {
        var parsed = ParseToolActivityPayload(payloadJson);

        return FormatToolHistory(parsed.Title, parsed.Detail, parsed.Status, parsed.Result);
    }

    private static string FormatToolHistory(string? title, string? detail, string? status, string? result) =>
        $"[Earlier tool call {title} {Shorten(detail)} finished with {status}. Output: {Shorten(result)}]";

    private static string Shorten(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "(none)" : value.Length <= MaxHistoryToolTextLength ? value : $"{value[..MaxHistoryToolTextLength]}...";

    private static string FormatHistoryMessage(ChatMessageRole role, ChatMessageContentType contentType, string content, string? fileName, string? agentName = null)
    {
        var prefix = role == ChatMessageRole.User
            ? "User"
            : !string.IsNullOrWhiteSpace(agentName) ? $"Assistant ({agentName})" : "Assistant";
        var text = contentType switch
        {
            ChatMessageContentType.Image => "[image]",
            ChatMessageContentType.File => $"[file: {fileName}]",
            _ => content
        };

        return $"{prefix}: {text}";
    }

    private void OnAgentConnected(Guid agentId)
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(async () =>
        {
            try
            {
                await RefreshChatableAgentsAsync();
                await RefreshActiveAgentPresenceAsync();
                await FlushPendingMessagesAsync();
                StateHasChanged();
            }
            catch
            {
                // ignore
            }
        });
    }

    private void OnAgentDisconnected(Guid agentId)
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(async () =>
        {
            try
            {
                var interruptedSessionIds = _typingBySession
                    .Where(x => x.Value.Contains(agentId))
                    .Select(x => x.Key)
                    .Concat(_streamingMessages.Keys.Where(x => x.AgentId == agentId).Select(x => x.SessionId))
                    .Distinct()
                    .ToList();

                foreach (var sessionId in interruptedSessionIds)
                {
                    await FinalizeStreamingAsync(sessionId, agentId);
                }

                if (ActiveSession != null && interruptedSessionIds.Contains(ActiveSession.Id))
                {
                    await Message.Error(L["ChatAgentDisconnected"]);
                    await RefreshPendingApprovalsAsync(ActiveSession.Id);
                }

                await RefreshActiveAgentPresenceAsync();
                StateHasChanged();
            }
            catch
            {
                // ignore
            }
        });
    }

    private async Task RefreshChatableAgentsAsync()
    {
        ChatableAgents = await ChatSessionAppService.GetChatableAgentsAsync();
    }

    private async Task RefreshActiveAgentPresenceAsync()
    {
        ActiveAgentPresence = ActiveSession == null
            ? AgentPresenceStatus.Unknown
            : await ChatService.GetAgentPresenceAsync(ActiveSession.AgentId);
    }

    private void StartStatusRefreshTimer()
    {
        _statusTimerCts = new CancellationTokenSource();
        _ = RunStatusRefreshLoopAsync(_statusTimerCts.Token);
    }

    private async Task RunStatusRefreshLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(15), token);

                if (_disposed)
                {
                    return;
                }

                await InvokeAsync(async () =>
                {
                    await RefreshChatableAgentsAsync();
                    await RefreshActiveAgentPresenceAsync();
                    await FlushPendingMessagesAsync();
                    await UpdateRateLimitInfo();
                });
            }
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
        catch
        {
            // ignore
        }
    }

    private async Task FlushPendingMessagesAsync()
    {
        if (_disposed || _isFlushingPending)
        {
            return;
        }

        _isFlushingPending = true;

        try
        {
            var pendingMessages = await ChatSessionAppService.GetPendingUserMessagesAsync();

            if (pendingMessages.Count == 0)
            {
                return;
            }

            foreach (var group in pendingMessages.GroupBy(x => x.ChatSessionId))
            {
                ChatSessionDto session;

                try
                {
                    session = await ChatSessionAppService.GetAsync(group.Key);
                }
                catch
                {
                    // ignore
                    continue;
                }

                foreach (var pendingMessage in group)
                {
                    var targets = pendingMessage.AgentId.HasValue
                        ? [pendingMessage.AgentId.Value]
                        : ResolveTargets(session, pendingMessage.ContentType == ChatMessageContentType.Text ? pendingMessage.Content : string.Empty);

                    var history = BuildHistoryFromDto(session.Messages, pendingMessage.CreationTime, session.Mode == ChatSessionMode.Multi);
                    AgentChatAttachmentEto? attachment = pendingMessage.ContentType == ChatMessageContentType.Text
                        ? null
                        : new AgentChatAttachmentEto
                        {
                            DataUrl = pendingMessage.Content,
                            FileName = pendingMessage.FileName ?? string.Empty,
                            ContentType = pendingMessage.ContentType.ToString()
                        };

                    var sentAny = false;

                    foreach (var targetAgentId in targets)
                    {
                        EnsureRegistered(session.Id, targetAgentId);

                        try
                        {
                            if (await ChatService.SendChatMessageDirectToAgentAsync(
                                    targetAgentId,
                                    session.Id,
                                    pendingMessage.Content,
                                    history,
                                    attachment
                                ))
                            {
                                sentAny = true;
                                SetTyping(session.Id, targetAgentId);
                            }
                        }
                        catch
                        {
                            // ignore
                        }
                    }

                    if (sentAny)
                    {
                        await MarkDeliveredUiAsync(pendingMessage.Id);
                    }
                }
            }
        }
        catch
        {
            // ignore
        }
        finally
        {
            _isFlushingPending = false;
        }
    }

    private void EnsureRegistered(Guid sessionId, Guid agentId)
    {
        var key = (sessionId, agentId);

        if (_registrations.TryGetValue(key, out var currentRegistrationId)
            && ChatService.IsRegistered(sessionId, agentId, currentRegistrationId))
        {
            return;
        }

        var registrationId = ChatService.RegisterSessionConnection(
            sessionId,
            agentId,
            (agentIdParameter, response) => ReceiveChatResponseAsync(sessionId, ParseAgentId(agentIdParameter), response),
            (agentIdParameter, imageData) => ReceiveImageResponseAsync(sessionId, ParseAgentId(agentIdParameter), imageData),
            agentIdParameter => ReceiveTypingIndicatorAsync(sessionId, ParseAgentId(agentIdParameter)),
            (agentIdParameter, status) => ReceiveImageGenerationStatusAsync(sessionId, ParseAgentId(agentIdParameter), status),
            (agentIdParameter, chunk) => ReceiveChatStreamChunkAsync(sessionId, ParseAgentId(agentIdParameter), chunk),
            agentIdParameter => ReceiveChatStreamEndAsync(sessionId, ParseAgentId(agentIdParameter)),
            (agentIdParameter, payloadJson) => ReceiveToolActivityAsync(sessionId, ParseAgentId(agentIdParameter), payloadJson),
            _ => ReceivePendingActionNotificationAsync(sessionId),
            agentIdParameter => ReceiveAgentOfflineAsync(sessionId, ParseAgentId(agentIdParameter))
        );

        _registrations[key] = registrationId;
    }

    private void UnregisterSession(Guid sessionId)
    {
        var keys = _registrations.Keys.Where(x => x.Item1 == sessionId).ToList();

        foreach (var key in keys)
        {
            ChatService.UnregisterSessionConnection(key.Item1, key.Item2, _registrations[key]);
            _registrations.Remove(key);
            _streamBuffers.Remove(key);
            _streamingMessages.Remove(key);
            _imageStatuses.Remove(key);
        }

        _typingBySession.Remove(sessionId);
    }

    private bool IsActiveSession(Guid sessionId) => ActiveSession?.Id == sessionId;

    private static Guid ParseAgentId(string agentId) =>
        Guid.TryParse(agentId, out var parsed) ? parsed : Guid.Empty;

    private void SetTyping(Guid sessionId, Guid agentId)
    {
        if (!_typingBySession.TryGetValue(sessionId, out var agents))
        {
            agents = [];
            _typingBySession[sessionId] = agents;
        }

        agents.Add(agentId);
        ScheduleTypingTimeout(sessionId, agentId);
        _pendingScroll = true;
    }

    private void ClearTyping(Guid sessionId, Guid agentId)
    {
        CancelTypingTimeout(sessionId, agentId);

        if (_typingBySession.TryGetValue(sessionId, out var agents))
        {
            agents.Remove(agentId);

            if (agents.Count == 0)
            {
                _typingBySession.Remove(sessionId);
            }
        }
    }

    private void ClearSessionTyping(Guid sessionId)
    {
        foreach (var key in _typingTimeouts.Keys.Where(x => x.SessionId == sessionId).ToList())
        {
            CancelTypingTimeout(key.SessionId, key.AgentId);
        }

        _typingBySession.Remove(sessionId);
    }

    private void ScheduleTypingTimeout(Guid sessionId, Guid agentId)
    {
        var key = (sessionId, agentId);

        if (_typingTimeouts.TryGetValue(key, out var existing))
        {
            existing.Cancel();
            existing.Dispose();
        }

        var timeoutCts = new CancellationTokenSource();
        _typingTimeouts[key] = timeoutCts;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                // ignore
            }

            await InvokeAsync(async () =>
            {
                if (_disposed
                    || !_typingTimeouts.TryGetValue(key, out var current)
                    || current != timeoutCts)
                {
                    return;
                }

                var wasTyping = _typingBySession.TryGetValue(sessionId, out var agents) && agents.Contains(agentId);

                if (wasTyping && AgentActivityRegistry.Get(agentId)?.State is AgentActivityState.Chatting or AgentActivityState.ExecutingAutomation)
                {
                    _typingTimeouts.Remove(key);
                    timeoutCts.Dispose();
                    ScheduleTypingTimeout(sessionId, agentId);
                    return;
                }

                _typingTimeouts.Remove(key);
                timeoutCts.Dispose();

                ClearTyping(sessionId, agentId);

                if (wasTyping && IsActiveSession(sessionId))
                {
                    await Message.Error(L["ChatAgentDidNotReply"]);
                    StateHasChanged();
                }
            });
        });
    }

    private void CancelTypingTimeout(Guid sessionId, Guid agentId)
    {
        var key = (sessionId, agentId);

        if (_typingTimeouts.TryGetValue(key, out var timeoutCts))
        {
            _typingTimeouts.Remove(key);
            timeoutCts.Cancel();
            timeoutCts.Dispose();
        }
    }

    private Task<ChatSessionMessageDto> AppendTrustedMessageAsync(AppendChatSessionMessageDto dto) =>
        ChatSessionAppService.AppendMessageForUserAsync(_circuitUserId ?? CurrentUser.GetId(), dto);

    private async Task<ChatSessionMessageDto?> PersistAssistantMessageAsync(
        Guid sessionId,
        Guid agentId,
        ChatMessageContentType contentType,
        string content)
    {
        try
        {
            var dto = new AppendChatSessionMessageDto
            {
                ChatSessionId = sessionId,
                AgentId = agentId == Guid.Empty ? null : agentId,
                Role = ChatMessageRole.Assistant,
                ContentType = contentType,
                Content = content
            };

            return await AppendTrustedMessageAsync(dto);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to persist assistant chat message for session {SessionId}", sessionId);
            return null;
        }
    }

    private async Task ReceiveChatResponseAsync(Guid sessionId, Guid agentId, string response)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                var savedMessage = await PersistAssistantMessageAsync(sessionId, agentId, ChatMessageContentType.Text, response);

                if (savedMessage != null)
                {
                    TouchSession(sessionId, savedMessage.CreationTime, null);
                }

                ClearTyping(sessionId, agentId);
                _imageStatuses.Remove((sessionId, agentId));

                if (IsActiveSession(sessionId))
                {
                    ChatMessages.Add(new UiChatMessage
                    {
                        Id = savedMessage?.Id ?? Guid.Empty,
                        AgentId = agentId,
                        Role = ChatMessageRole.Assistant,
                        ContentType = ChatMessageContentType.Text,
                        Content = response,
                        Timestamp = savedMessage?.CreationTime ?? DateTime.UtcNow,
                        HtmlContent = MarkdownHelper.ConvertToHtml(response)
                    });
                }

                await CollectSynthesisReplyAsync(sessionId, agentId, response);
                await RefreshPendingActionsAsync(sessionId);
                await RefreshPendingApprovalsIfAnyAsync(sessionId);

                await ScrollChatToBottom();
                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveImageResponseAsync(Guid sessionId, Guid agentId, string imageData)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                var savedMessage = await PersistAssistantMessageAsync(sessionId, agentId, ChatMessageContentType.Image, imageData);

                if (savedMessage != null)
                {
                    TouchSession(sessionId, savedMessage.CreationTime, null);
                }

                ClearTyping(sessionId, agentId);
                _imageStatuses.Remove((sessionId, agentId));

                if (IsActiveSession(sessionId))
                {
                    ChatMessages.Add(new UiChatMessage
                    {
                        Id = savedMessage?.Id ?? Guid.Empty,
                        AgentId = agentId,
                        Role = ChatMessageRole.Assistant,
                        ContentType = ChatMessageContentType.Image,
                        Content = imageData,
                        Timestamp = savedMessage?.CreationTime ?? DateTime.UtcNow
                    });
                }

                await CollectSynthesisReplyAsync(sessionId, agentId, "[image]");

                await ScrollChatToBottom();
                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveAgentOfflineAsync(Guid sessionId, Guid agentId)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                ClearTyping(sessionId, agentId);
                _imageStatuses.Remove((sessionId, agentId));

                if (IsActiveSession(sessionId))
                {
                    await Message.Error(L["ChatAgentOffline"]);
                    StateHasChanged();
                }
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveTypingIndicatorAsync(Guid sessionId, Guid agentId)
    {
        if (_disposed || !IsActiveSession(sessionId))
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                SetTyping(sessionId, agentId);
                _imageStatuses.Remove((sessionId, agentId));
                await ScrollChatToBottom();
                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveImageGenerationStatusAsync(Guid sessionId, Guid agentId, string status)
    {
        if (_disposed || !IsActiveSession(sessionId))
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                ClearTyping(sessionId, agentId);
                _imageStatuses[(sessionId, agentId)] = status;
                await ScrollChatToBottom();
                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveChatStreamChunkAsync(Guid sessionId, Guid agentId, string chunk)
    {
        if (string.IsNullOrEmpty(chunk) || _disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                var key = (sessionId, agentId);
                _streamBuffers[key] = _streamBuffers.GetValueOrDefault(key, string.Empty) + chunk;

                if (!IsActiveSession(sessionId))
                {
                    return;
                }

                ClearTyping(sessionId, agentId);
                _imageStatuses.Remove(key);

                if (!_streamingMessages.TryGetValue(key, out var streamingMessage))
                {
                    streamingMessage = new UiChatMessage
                    {
                        AgentId = agentId,
                        Role = ChatMessageRole.Assistant,
                        ContentType = ChatMessageContentType.Text,
                        Content = chunk,
                        Timestamp = DateTime.UtcNow,
                        IsStreaming = true,
                        HtmlContent = MarkdownHelper.ConvertToHtmlForStreaming(chunk)
                    };
                    _streamingMessages[key] = streamingMessage;
                    ChatMessages.Add(streamingMessage);
                }
                else
                {
                    streamingMessage.Content += chunk;
                    streamingMessage.HtmlContent = MarkdownHelper.ConvertToHtmlForStreaming(streamingMessage.Content);
                }

                await ScrollChatToBottom();
                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveChatStreamEndAsync(Guid sessionId, Guid agentId)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(() => FinalizeStreamingAsync(sessionId, agentId, collectSynthesis: true));
        }
        catch
        {
            // ignore
        }
    }

    private async Task FinalizeStreamingAsync(Guid sessionId, Guid agentId, bool collectSynthesis = false)
    {
        var key = (sessionId, agentId);

        _streamBuffers.TryGetValue(key, out var content);
        _streamBuffers.Remove(key);

        ChatSessionMessageDto? savedMessage = null;

        if (content is { Length: > 0 })
        {
            savedMessage = await PersistAssistantMessageAsync(sessionId, agentId, ChatMessageContentType.Text, content);
        }

        if (savedMessage != null)
        {
            TouchSession(sessionId, savedMessage.CreationTime, null);
        }

        ClearTyping(sessionId, agentId);
        _imageStatuses.Remove(key);

        if (IsActiveSession(sessionId) && _streamingMessages.TryGetValue(key, out var streamingMessage))
        {
            streamingMessage.Id = savedMessage?.Id ?? Guid.Empty;
            streamingMessage.IsStreaming = false;
            streamingMessage.HtmlContent = MarkdownHelper.ConvertToHtml(streamingMessage.Content);
            _streamingMessages.Remove(key);
        }

        if (collectSynthesis && content is { Length: > 0 })
        {
            await CollectSynthesisReplyAsync(sessionId, agentId, content);
        }

        await RefreshPendingActionsAsync(sessionId);
        await RefreshPendingApprovalsIfAnyAsync(sessionId);

        await ScrollChatToBottom();
        StateHasChanged();
    }

    private void TouchSession(Guid sessionId, DateTime lastMessageAt, string? firstUserMessage)
    {
        var session = Sessions.FirstOrDefault(x => x.Id == sessionId);

        if (session == null)
        {
            return;
        }

        session.LastMessageAt = lastMessageAt;

        if (firstUserMessage != null && string.IsNullOrWhiteSpace(session.Title))
        {
            session.Title = CreateTitle(firstUserMessage);

            if (ActiveSession?.Id == sessionId)
            {
                ActiveSession.Title = session.Title;
            }
        }

        Sessions.Remove(session);
        Sessions.Insert(0, session);
    }

    private static string CreateTitle(string content)
    {
        var firstLine = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? string.Empty;

        return firstLine.Length <= MaxTitleLength ? firstLine : firstLine[..MaxTitleLength].Trim();
    }

    private string GetSessionTitle(ChatSessionListDto session) =>
        string.IsNullOrWhiteSpace(session.Title) ? L["ChatUntitled"] : session.Title;

    private string GetSessionTitle(ChatSessionDto session) =>
        string.IsNullOrWhiteSpace(session.Title) ? L["ChatUntitled"] : session.Title;

    private string FormatSessionTime(ChatSessionListDto session) =>
        FormatDateTime(session.LastMessageAt ?? session.CreationTime, "dd MMM HH:mm");

    private static string GetStatusBadgeClass(AgentStatus status) => status switch
    {
        AgentStatus.Draft => "oa-badge-light",
        AgentStatus.Creating => "oa-badge-info",
        AgentStatus.Running => "oa-badge-success",
        AgentStatus.Stopped => "oa-badge-dark",
        AgentStatus.Error => "oa-badge-danger",
        AgentStatus.Suspended => "oa-badge-warning",
        _ => "oa-badge-light"
    };

    private UiChatMessage ToUiMessage(ChatSessionMessageDto message)
    {
        var uiMessage = new UiChatMessage
        {
            Id = message.Id,
            AgentId = message.AgentId,
            Role = message.Role,
            ContentType = message.ContentType,
            Content = message.Content,
            FileName = message.FileName,
            IsPending = message.Role == ChatMessageRole.User && message.DeliveredAt == null,
            Timestamp = message.CreationTime,
            HtmlContent = message.Role == ChatMessageRole.Assistant && message.ContentType == ChatMessageContentType.Text
                ? MarkdownHelper.ConvertToHtml(message.Content)
                : null
        };

        if (message.ContentType == ChatMessageContentType.ToolActivity)
        {
            ApplyToolActivityPayload(uiMessage, message.Content);
        }

        return uiMessage;
    }

    private List<string> MentionSuggestions
    {
        get
        {
            if (ActiveSession is not { Mode: ChatSessionMode.Multi } session)
            {
                return [];
            }

            var atIndex = CurrentMessage.LastIndexOf('@');

            if (atIndex < 0 || (atIndex > 0 && !char.IsWhiteSpace(CurrentMessage[atIndex - 1])))
            {
                return [];
            }

            var typed = CurrentMessage[(atIndex + 1)..];

            if (typed.Contains('\n'))
            {
                return [];
            }

            return GetSessionAgentIds(session)
                .Select(id => GetAgentName(session, id))
                .Prepend("all")
                .Where(name => !string.IsNullOrWhiteSpace(name) && name.Contains(typed, StringComparison.OrdinalIgnoreCase))
                .Distinct()
                .ToList();
        }
    }

    private void InsertMention(string name)
    {
        var atIndex = CurrentMessage.LastIndexOf('@');

        if (atIndex >= 0)
        {
            CurrentMessage = $"{CurrentMessage[..atIndex]}@{name} ";
        }
    }

    private async Task OnChatKey(KeyboardEventArgs e)
    {
        if (e is { Key: "Enter", ShiftKey: false })
        {
            await Task.Delay(100);
            await SendChatMessage();
        }
    }

    private Task ScrollChatToBottom(bool force = false)
    {
        _pendingScroll = true;
        _pendingScrollForce |= force;

        return Task.CompletedTask;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_pendingScroll)
        {
            return;
        }

        _pendingScroll = false;
        var force = _pendingScrollForce;
        _pendingScrollForce = false;

        try
        {
            await JSRuntime.InvokeVoidAsync("window.OmniAgent.scrollToBottom", ".chat-messages-container", force);
        }
        catch
        {
            // ignore
        }
    }

    private string GetRateLimitBadgeClass()
    {
        if (RateLimitInfo == null)
        {
            return "oa-badge-light";
        }

        var minuteUsagePercentage = RateLimitInfo.MaxRequestsPerMinute > 0
            ? 1.0 - (double) RateLimitInfo.AvailableRequestsThisMinute / RateLimitInfo.MaxRequestsPerMinute
            : 0.0;

        var hourUsagePercentage = RateLimitInfo.MaxRequestsPerHour > 0
            ? 1.0 - (double) RateLimitInfo.AvailableRequestsThisHour / RateLimitInfo.MaxRequestsPerHour
            : 0.0;

        var maxUsagePercentage = Math.Max(minuteUsagePercentage, hourUsagePercentage);

        return maxUsagePercentage switch
        {
            >= 0.9 => "oa-badge-danger",
            >= 0.7 => "oa-badge-warning",
            >= 0.5 => "oa-badge-info",
            _ => "oa-badge-success"
        };
    }

    private string GetRateLimitText()
    {
        if (RateLimitInfo == null)
        {
            return "";
        }

        var parts = new List<string>();

        if (RateLimitInfo.MaxRequestsPerMinute > 0)
        {
            parts.Add($"{RateLimitInfo.AvailableRequestsThisMinute}/{RateLimitInfo.MaxRequestsPerMinute} min");
        }

        if (RateLimitInfo.MaxRequestsPerHour > 0)
        {
            parts.Add($"{RateLimitInfo.AvailableRequestsThisHour}/{RateLimitInfo.MaxRequestsPerHour} hour");
        }

        return parts.Count > 0 ? string.Join(" | ", parts) : string.Empty;
    }

    private void OnAgentActivityUpdated(AgentActivityDto activity)
    {
        if (_disposed)
        {
            return;
        }

        _ = InvokeAsync(() =>
        {
            _agentActivities[activity.AgentId] = activity;
        });
    }

    private async Task ReceivePendingActionNotificationAsync(Guid sessionId)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                await RefreshPendingActionsAsync(sessionId);

                if (IsActiveSession(sessionId))
                {
                    await ScrollChatToBottom();
                }

                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task ReceiveToolActivityAsync(Guid sessionId, Guid agentId, string payloadJson)
    {
        if (_disposed || string.IsNullOrWhiteSpace(payloadJson))
        {
            return;
        }

        try
        {
            var parsed = ParseToolActivityPayload(payloadJson);

            await InvokeAsync(async () =>
            {
                ScheduleTypingTimeout(sessionId, agentId);

                var isFinal = parsed.Status is not (ToolStatusRunning or ToolStatusAwaitingApproval);
                ChatSessionMessageDto? savedMessage = null;

                if (isFinal)
                {
                    savedMessage = await PersistAssistantMessageAsync(
                        sessionId,
                        agentId,
                        ChatMessageContentType.ToolActivity,
                        payloadJson);
                }

                if (savedMessage != null)
                {
                    TouchSession(sessionId, savedMessage.CreationTime, null);
                }

                if (!IsActiveSession(sessionId))
                {
                    return;
                }

                if (parsed.Status == ToolStatusAwaitingApproval || _pendingApprovals.Count > 0)
                {
                    await RefreshPendingApprovalsAsync(sessionId);
                }

                var existing = ChatMessages.FirstOrDefault(x =>
                    x.ContentType == ChatMessageContentType.ToolActivity
                    && x.ToolCallId == parsed.ToolCallId
                    && x.AgentId == agentId);

                if (existing == null)
                {
                    ChatMessages.Add(new UiChatMessage
                    {
                        Id = savedMessage?.Id ?? Guid.Empty,
                        AgentId = agentId,
                        Role = ChatMessageRole.Assistant,
                        ContentType = ChatMessageContentType.ToolActivity,
                        Content = payloadJson,
                        Timestamp = savedMessage?.CreationTime ?? DateTime.UtcNow,
                        ToolCallId = parsed.ToolCallId,
                        ToolTitle = parsed.Title,
                        ToolDetail = parsed.Detail,
                        ToolStatus = parsed.Status,
                        ToolResultPreview = parsed.Result,
                        ToolDurationMs = parsed.DurationMs
                    });
                }
                else
                {
                    existing.ToolStatus = parsed.Status;
                    existing.ToolTitle = parsed.Title;

                    if (!string.IsNullOrWhiteSpace(parsed.Detail))
                    {
                        existing.ToolDetail = parsed.Detail;
                    }

                    if (!string.IsNullOrWhiteSpace(parsed.Result))
                    {
                        existing.ToolResultPreview = parsed.Result;
                    }

                    if (parsed.DurationMs.HasValue)
                    {
                        existing.ToolDurationMs = parsed.DurationMs;
                    }

                    if (savedMessage != null)
                    {
                        existing.Id = savedMessage.Id;
                    }
                }

                await ScrollChatToBottom();
                StateHasChanged();
            });
        }
        catch
        {
            // ignore
        }
    }

    private async Task RefreshPendingActionsAsync(Guid sessionId)
    {
        try
        {
            var userId = _circuitUserId ?? CurrentUser.Id;

            if (userId == null)
            {
                return;
            }

            _pendingActionsBySession[sessionId] =
                await ChatPendingActionAppService.GetBySessionAsync(userId.Value, sessionId);
        }
        catch
        {
            // ignore
        }
    }

    private Task RefreshPendingApprovalsIfAnyAsync(Guid sessionId) =>
        _pendingApprovals.Count > 0 && IsActiveSession(sessionId)
            ? RefreshPendingApprovalsAsync(sessionId)
            : Task.CompletedTask;

    private async Task RefreshPendingApprovalsAsync(Guid sessionId)
    {
        try
        {
            // Agent events arrive outside the request, where the signed-in user is not set.
            using var principal = _circuitPrincipal == null ? null : CurrentPrincipalAccessor.Change(_circuitPrincipal);

            var approvals = await ApprovalAppService.GetPendingByChatSessionAsync(sessionId);

            if (IsActiveSession(sessionId))
            {
                _pendingApprovals = approvals;
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private string? GetApprovalAnswer(Guid id) => _approvalAnswers.GetValueOrDefault(id);

    private void SetApprovalAnswer(Guid id, string? answer) => _approvalAnswers[id] = answer;

    private async Task DecideApprovalAsync(ApprovalRequestDto approval, bool approved)
    {
        if (_decidingApprovals.Contains(approval.Id))
        {
            return;
        }

        if (!approved && !await Message.Confirm(L["ApprovalRejectConfirmation", approval.Action]))
        {
            return;
        }

        _decidingApprovals.Add(approval.Id);

        try
        {
            await ApprovalAppService.DecideAsync(
                new ApprovalDecideDto
                {
                    Id = approval.Id,
                    Approved = approved,
                    Answer = approved ? GetApprovalAnswer(approval.Id) : null
                }
            );

            await Message.Success(approved ? L["ApprovalApproved"] : L["ApprovalRejected"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
        finally
        {
            _decidingApprovals.Remove(approval.Id);
        }

        if (ActiveSession != null)
        {
            await RefreshPendingApprovalsAsync(ActiveSession.Id);
        }
    }

    private async Task ConfirmPendingActionAsync(ChatPendingActionDto action)
    {
        if (_busyPendingActions.Contains(action.Id))
        {
            return;
        }

        _busyPendingActions.Add(action.Id);

        try
        {
            var userId = CurrentUser.GetId();
            var executed = await ChatPendingActionAppService.ExecuteAsync(userId, action.Id);

            await RefreshPendingActionsAsync(action.ChatSessionId);

            var text = executed.Status == ChatPendingActionStatus.Executed
                ? executed.ResultMessage ?? executed.Title
                : $"{executed.Title} — {executed.ErrorMessage}";

            await AppendSystemMessageAsync(action.ChatSessionId, text);
            await NotifyAgentAboutPendingActionAsync(executed, confirmed: true);
        }
        catch (Exception ex)
        {
            await Message.Error(ex.Message);
        }
        finally
        {
            _busyPendingActions.Remove(action.Id);
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task CancelPendingActionAsync(ChatPendingActionDto action)
    {
        if (_busyPendingActions.Contains(action.Id))
        {
            return;
        }

        _busyPendingActions.Add(action.Id);

        try
        {
            var userId = CurrentUser.GetId();
            var cancelled = await ChatPendingActionAppService.CancelAsync(userId, action.Id);

            await RefreshPendingActionsAsync(action.ChatSessionId);
            await AppendSystemMessageAsync(
                action.ChatSessionId,
                L["ChatPendingActionCancelledMessage", cancelled.Title].Value);
            await NotifyAgentAboutPendingActionAsync(cancelled, confirmed: false);
        }
        catch (Exception ex)
        {
            await Message.Error(ex.Message);
        }
        finally
        {
            _busyPendingActions.Remove(action.Id);
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task AppendSystemMessageAsync(Guid sessionId, string text)
    {
        try
        {
            var saved = await AppendTrustedMessageAsync(new AppendChatSessionMessageDto
            {
                ChatSessionId = sessionId,
                Role = ChatMessageRole.System,
                ContentType = ChatMessageContentType.Text,
                Content = text
            });

            TouchSession(sessionId, saved.CreationTime, null);

            if (IsActiveSession(sessionId))
            {
                ChatMessages.Add(ToUiMessage(saved));
                await ScrollChatToBottom();
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task NotifyAgentAboutPendingActionAsync(ChatPendingActionDto action, bool confirmed)
    {
        var followUp = confirmed
            ? $"[User confirmed action] {action.Title}\nResult: {action.ResultMessage ?? action.ErrorMessage}\nBriefly report the outcome to the user."
            : $"[User cancelled action] {action.Title}\nInform the user that it was cancelled.";

        List<string>? history = IsActiveSession(action.ChatSessionId) ? BuildHistoryFromUi(null) : null;

        if (await ChatService.SendChatMessageToSessionAsync(
                action.ChatSessionId,
                action.RequestedByAgentId,
                followUp,
                history,
                null))
        {
            SetTyping(action.ChatSessionId, action.RequestedByAgentId);
        }
    }

    private List<ChatPendingActionDto> GetVisiblePendingActions()
    {
        if (ActiveSession == null)
        {
            return [];
        }

        var actions = _pendingActionsBySession.GetValueOrDefault(ActiveSession.Id, []);
        var visible = actions.Where(x => x.Status == ChatPendingActionStatus.Pending).ToList();
        var latestCompleted = actions
            .Where(x => x.Status != ChatPendingActionStatus.Pending)
            .OrderByDescending(x => x.CreationTime)
            .FirstOrDefault();

        if (latestCompleted != null)
        {
            visible.Add(latestCompleted);
        }

        return visible;
    }

    private void TogglePendingAction(ChatPendingActionDto action)
    {
        if (action.Status == ChatPendingActionStatus.Pending)
        {
            return;
        }

        if (!_expandedPendingActions.Remove(action.Id))
        {
            _expandedPendingActions.Add(action.Id);
        }
    }

    private string GetPendingExpiryText(ChatPendingActionDto action)
    {
        var remaining = action.ExpiresAtUtc - DateTime.UtcNow;

        return remaining <= TimeSpan.Zero
            ? L["ChatPendingActionExpiredLabel"].Value
            : L["ChatPendingActionExpiresIn", (int)Math.Ceiling(remaining.TotalMinutes)].Value;
    }

    private string FormatPendingParameters(ChatPendingActionDto action)
    {
        try
        {
            using var document = JsonDocument.Parse(action.ParametersJson);
            var parts = new List<string>();

            foreach (var property in document.RootElement.EnumerateObject())
            {
                var value = property.Value.ValueKind switch
                {
                    JsonValueKind.String => property.Value.GetString(),
                    JsonValueKind.Number => property.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Array => $"{property.Value.GetArrayLength()} item(s)",
                    JsonValueKind.Object => "{...}",
                    _ => string.Empty
                };

                parts.Add($"{property.Name}: {value}");
            }

            var text = string.Join(" • ", parts);

            return text.Length > 500 ? text[..500] : text;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static (string ToolCallId, string Title, string? Detail, string Status, string? Result, long? DurationMs) ParseToolActivityPayload(string payloadJson)
    {
        using var document = JsonDocument.Parse(payloadJson);
        var root = document.RootElement;

        return (
            GetJsonString(root, "toolCallId") ?? Guid.NewGuid().ToString("N"),
            GetJsonString(root, "title") ?? "Tool",
            GetJsonString(root, "detail"),
            GetJsonString(root, "status") ?? "running",
            GetJsonString(root, "resultPreview"),
            root.TryGetProperty("durationMs", out var duration) && duration.ValueKind == JsonValueKind.Number && duration.TryGetInt64(out var durationMs) ? durationMs : null);
    }

    private static void ApplyToolActivityPayload(UiChatMessage message, string payloadJson)
    {
        try
        {
            var parsed = ParseToolActivityPayload(payloadJson);
            message.ToolCallId = parsed.ToolCallId;
            message.ToolTitle = parsed.Title;
            message.ToolDetail = parsed.Detail;
            message.ToolStatus = parsed.Status;
            message.ToolResultPreview = parsed.Result;
            message.ToolDurationMs = parsed.DurationMs;
        }
        catch
        {
            message.ToolTitle = "Tool";
            message.ToolStatus = "success";
        }
    }

    private static string? GetJsonString(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? GetVisibleToolResultPreview(UiChatMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.ToolResultPreview))
        {
            return null;
        }

        var detail = message.ToolDetail?.Trim();
        var result = message.ToolResultPreview.Trim();

        return !string.IsNullOrWhiteSpace(detail) && (detail.Contains(result) || result.Contains(detail))
            ? null
            : message.ToolResultPreview;
    }

    private static string GetToolDurationText(UiChatMessage message) =>
        message.ToolDurationMs is not { } durationMs
            ? string.Empty
            : durationMs >= 1000 ? $"{durationMs / 1000.0:F1}s" : $"{durationMs}ms";

    private string GetFleetDotColor(ChatableAgentDto agent)
    {
        var activity = _agentActivities.GetValueOrDefault(agent.Id);

        if (activity != null)
        {
            return activity.State switch
            {
                AgentActivityState.ExecutingAutomation => "#22c55e",
                AgentActivityState.Chatting => "#0ea5e9",
                AgentActivityState.Listening => "#eab308",
                AgentActivityState.Error => "#ef4444",
                _ => "#94a3b8"
            };
        }

        return agent.Status switch
        {
            AgentStatus.Running => "#22c55e",
            AgentStatus.Error => "#ef4444",
            AgentStatus.Creating => "#eab308",
            AgentStatus.Draft => "#eab308",
            AgentStatus.Stopped => "#94a3b8",
            _ => "#cbd5e1"
        };
    }

    private string GetAgentActivityText(Guid agentId)
    {
        var activity = _agentActivities.GetValueOrDefault(agentId);

        return activity != null && AgentActivityRedaction.CanSeeText(
                activity,
                Sessions.Select(x => x.Id),
                ChatableAgents.Any(x => x.Id == agentId && x.IsShared)
            )
            ? activity.Title ?? activity.Detail ?? string.Empty
            : string.Empty;
    }

    private string GetFleetAgentText(ChatableAgentDto agent)
    {
        var activityText = GetAgentActivityText(agent.Id);

        return string.IsNullOrWhiteSpace(activityText)
            ? agent.Status.GetLocalizedName(L)
            : activityText;
    }

    private async Task OpenAgentFromFleetAsync(ChatableAgentDto agent)
    {
        try
        {
            var existing = (await ChatSessionAppService.GetPagedListAsync(new ChatSessionListRequestDto
            {
                OwnedOnly = true,
                AgentId = agent.Id,
                Mode = ChatSessionMode.Direct,
                PageSize = 1
            })).Items.FirstOrDefault();

            if (existing != null)
            {
                await SelectSessionAsync(existing);
            }
            else
            {
                await CreateSessionAsync(agent);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    public ValueTask DisposeAsync()
    {
        _disposed = true;

        ChatService.AgentConnected -= OnAgentConnected;
        ChatService.AgentDisconnected -= OnAgentDisconnected;
        ChatService.AgentActivityUpdated -= OnAgentActivityUpdated;

        foreach (var timeoutCts in _typingTimeouts.Values.ToList())
        {
            timeoutCts.Cancel();
            timeoutCts.Dispose();
        }

        _typingTimeouts.Clear();

        foreach (var synthesis in _syntheses.Values.ToList())
        {
            synthesis.TimeoutCts.Cancel();
            synthesis.TimeoutCts.Dispose();
        }

        _syntheses.Clear();

        _statusTimerCts?.Cancel();
        _statusTimerCts?.Dispose();
        _statusTimerCts = null;

        foreach (var ((sessionId, agentId), registrationId) in _registrations.ToList())
        {
            ChatService.UnregisterSessionConnection(sessionId, agentId, registrationId);
        }

        _registrations.Clear();

        return ValueTask.CompletedTask;
    }
}