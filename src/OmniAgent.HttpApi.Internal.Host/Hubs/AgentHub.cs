using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Chats;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using OmniAgent.Services;
using Volo.Abp;
using Volo.Abp.AspNetCore.SignalR;
using Volo.Abp.Clients;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Hubs;

[Authorize(OmniAgentPermissions.AgentApp.Default)]
public class AgentHub : AbpHub
{
    private const int MaxEventNameLength = 100;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly AgentChatService _chatService;
    private readonly AgentConnectionManager _connectionManager;
    private readonly AgentActivityRegistry _activityRegistry;
    private readonly AgentDisconnectHandler _disconnectHandler;

    private ICurrentClient CurrentClient => LazyServiceProvider.LazyGetRequiredService<ICurrentClient>();

    private IStringLocalizer Localizer => LazyServiceProvider.LazyGetRequiredService<IStringLocalizer<OmniAgentResource>>();

    public AgentHub(
        AgentChatService chatService,
        AgentConnectionManager connectionManager,
        AgentActivityRegistry activityRegistry,
        AgentDisconnectHandler disconnectHandler)
    {
        _chatService = chatService;
        _connectionManager = connectionManager;
        _activityRegistry = activityRegistry;
        _disconnectHandler = disconnectHandler;
    }

    public override async Task OnConnectedAsync()
    {
        var token = Context.GetHttpContext()?.Request.Headers[AgentClientConsts.HeaderName].ToString();
        var agent = await LazyServiceProvider.LazyGetRequiredService<AgentClientTokenResolver>().FindByTokenAsync(token);

        if (agent == null)
        {
            Context.Abort();
            return;
        }

        try
        {
            var replacedConnectionId = _connectionManager.AddConnection(Context.ConnectionId, agent.Id, agent.UserId);
            await _chatService.NotifyAgentConnectedAsync(agent.Id, agent.UserId);

            if (replacedConnectionId != null)
            {
                Logger.LogWarning("Agent {AgentId} connected again; the previous connection was replaced", agent.Id);
                await Groups.RemoveFromGroupAsync(replacedConnectionId, $"user-{agent.UserId}");
            }

            await FlushPendingAgentTasksAsync(agent.Id);

            await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{agent.UserId}");

            LazyServiceProvider.LazyGetService<AutomationDispatchSignal>()?.Notify();
        }
        catch
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }

    [AllowAnonymous]
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (!CurrentClient.IsAuthenticated || CurrentClient.Id != AgentClientConsts.ClientId)
        {
            return;
        }

        var info = _connectionManager.GetUserAndAgentId(Context.ConnectionId);
        if (info?.UserId != null)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user-{info.Value.UserId.Value}");
        }

        if (_connectionManager.RemoveConnection(Context.ConnectionId) && info != null)
        {
            await _chatService.NotifyAgentDisconnectedAsync(info.Value.AgentId, info.Value.UserId);
            _disconnectHandler.Schedule(info.Value.AgentId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task<bool> SendChatResponse(string agentId, string response, string sessionId)
    {
        if (!TryGetCallerAgent(agentId, out var id))
        {
            return false;
        }

        await _chatService.SendChatResponseToUserAsync(id, response, sessionId);

        return true;
    }

    public async Task<bool> SendChatStreamChunk(string agentId, string chunk, string sessionId)
    {
        if (!TryGetCallerAgent(agentId, out var id))
        {
            return false;
        }

        await _chatService.SendChatStreamChunkToUserAsync(id, chunk, sessionId);

        return true;
    }

    public async Task<bool> SendChatStreamEnd(string agentId, string sessionId)
    {
        if (!TryGetCallerAgent(agentId, out var id))
        {
            return false;
        }

        await _chatService.SendChatStreamEndToUserAsync(id, sessionId);

        return true;
    }

    public async Task SendImageResponse(string agentId, string imageData, string sessionId)
    {
        if (TryGetCallerAgent(agentId, out var id))
        {
            await _chatService.SendImageResponseToUserAsync(id, imageData, sessionId);
        }
    }

    public async Task SendTypingIndicator(string agentId, string sessionId)
    {
        if (TryGetCallerAgent(agentId, out var id))
        {
            await _chatService.SendTypingIndicatorToUserAsync(id, sessionId);
        }
    }

    public async Task SendImageGenerationStatus(string agentId, string status, string sessionId)
    {
        if (TryGetCallerAgent(agentId, out var id))
        {
            await _chatService.SendImageGenerationStatusToUserAsync(id, status, sessionId);
        }
    }

    public async Task SendEventTriggeredAutomations(string eventName, Dictionary<string, string?> eventData)
    {
        await Clients.Caller.SendAsync("ProcessEventTriggeredAutomations", eventName, eventData, CancellationToken.None);
    }

    public async Task<List<Dictionary<string, object?>>> SendEventTriggeredAutomationsWithResponse(string eventName, Dictionary<string, string?> eventData)
    {
        return await Clients.Caller.InvokeAsync<List<Dictionary<string, object?>>>("ProcessEventTriggeredAutomations", eventName, eventData, CancellationToken.None);
    }

    public async Task PublishAgentEvent(string eventName, Dictionary<string, string?> eventData)
    {
        var info = _connectionManager.GetUserAndAgentId(Context.ConnectionId);
        if (info?.UserId == null || !IsPublishableEventName(eventName))
        {
            return;
        }

        await Clients.OthersInGroup($"user-{info.Value.UserId.Value}").SendAsync("ProcessEventTriggeredAutomations", eventName, eventData, CancellationToken.None);
    }

    public async Task<List<Dictionary<string, object?>>> PublishAgentEventWithResponse(string eventName, Dictionary<string, string?> eventData)
    {
        var info = _connectionManager.GetUserAndAgentId(Context.ConnectionId);
        if (info?.UserId == null || !IsPublishableEventName(eventName))
        {
            return [];
        }

        var userConnections = _connectionManager.GetConnectionsForUser(info.Value.UserId.Value);
        var tasks = new List<Task<List<Dictionary<string, object?>>>>();
        var timeout = TimeSpan.FromSeconds(120);

        foreach (var connId in userConnections)
        {
            if (connId == Context.ConnectionId)
            {
                continue;
            }

            var task = Clients.Client(connId).InvokeAsync<List<Dictionary<string, object?>>>("ProcessEventTriggeredAutomations", eventName, eventData, CancellationToken.None);

            var timeoutTask = Task.WhenAny(task, Task.Delay(timeout))
                .ContinueWith(t => t.Result == task && task.Status == TaskStatus.RanToCompletion ? task.Result : []);

            tasks.Add(timeoutTask);
        }

        if (tasks.Count == 0)
        {
            return [];
        }

        try
        {
            var results = await Task.WhenAll(tasks);
            return [.. results.SelectMany(r => r)];
        }
        catch
        {
            return [];
        }
    }

    public async Task SendToolActivity(string agentId, string sessionId, string payloadJson)
    {
        if (TryGetCallerAgent(agentId, out var id))
        {
            await _chatService.SendToolActivityToUserAsync(id, sessionId, payloadJson);
        }
    }

    // Plugin events (such as AgentTaskReceived) are raised only by the server or the plugin that owns them.
    private bool IsPublishableEventName(string eventName)
    {
        if (!string.IsNullOrWhiteSpace(eventName)
            && eventName.Length <= MaxEventNameLength
            && !LazyServiceProvider.LazyGetRequiredService<AgentPluginManager>().IsPluginEventName(eventName))
        {
            return true;
        }

        Logger.LogWarning("Agent event {EventName} was rejected by the hub", eventName);

        return false;
    }

    private bool TryGetCallerAgent(string agentId, out Guid id) =>
        Guid.TryParse(agentId, out id) && _connectionManager.GetUserAndAgentId(Context.ConnectionId)?.AgentId == id;

    public async Task ReportAgentActivity(string payloadJson)
    {
        try
        {
            var info = _connectionManager.GetUserAndAgentId(Context.ConnectionId);

            if (info?.AgentId == null)
            {
                return;
            }

            var activity = JsonSerializer.Deserialize<AgentActivityDto>(payloadJson, JsonOptions);

            if (activity == null)
            {
                return;
            }

            activity.AgentId = info.Value.AgentId;
            _activityRegistry.Report(activity);
            await _chatService.NotifyActivityAsync(activity);
        }
        catch
        {
            // ignore
        }
    }

    public async Task<string> ExecuteChatQuery(string operation, string? sessionId, string? payloadJson)
    {
        try
        {
            var resolved = await ResolveCallerAsync(sessionId);

            if (resolved == null)
            {
                return ErrorJson("Not authorized for this request.");
            }

            var (userId, _) = resolved.Value;
            var parameters = ParseJsonObject(payloadJson);
            var managementService = LazyServiceProvider.LazyGetRequiredService<IChatAgentManagementAppService>();

            return operation switch
            {
                "ListAgents" => Serialize(await EnrichAsync(await managementService.ListAgentsAsync(userId), userId)),
                "GetAgent" => Serialize((await EnrichAsync([await managementService.GetAgentAsync(userId, GetRequiredString(parameters, "agentReference"))], userId))[0]),
                "ListAutomations" => Serialize(await managementService.ListAutomationsAsync(userId, GetOptionalString(parameters, "agentReference"))),
                "RecentLogs" => Serialize(await managementService.GetRecentLogsAsync(
                    userId,
                    GetRequiredString(parameters, "agentReference"),
                    GetInt(parameters, "take", 10),
                    GetBool(parameters, "onlyErrors", false))),
                "ListModelProviders" => Serialize(await managementService.ListModelProvidersAsync()),
                "GetTask" => Serialize(await LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>()
                    .GetAsync(GetRequiredGuid(parameters, "taskId"), userId)),
                "ListSessionTasks" => Serialize(await LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>()
                    .ListBySessionAsync(userId, GetRequiredGuid(parameters, "chatSessionId"))),
                _ => ErrorJson($"Unknown operation '{operation}'.")
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Chat query {Operation} failed", operation);

            return ErrorJson(ex.Message);
        }
    }

    public async Task<string> ProposeChatAction(string sessionId, string actionType, string title, string parametersJson)
    {
        try
        {
            var resolved = await ResolveCallerAsync(sessionId);

            if (resolved == null || !Guid.TryParse(sessionId, out var sessionGuid))
            {
                return ErrorJson("Not authorized for this request.");
            }

            var (userId, callerAgentId) = resolved.Value;
            var pendingActionService = LazyServiceProvider.LazyGetRequiredService<IChatPendingActionAppService>();

            var action = await pendingActionService.CreateAsync(userId, new CreateChatPendingActionDto
            {
                ChatSessionId = sessionGuid,
                RequestedByAgentId = callerAgentId,
                ActionType = actionType,
                Title = title,
                ParametersJson = parametersJson
            });

            await _chatService.NotifyPendingActionAsync(sessionGuid);

            return Serialize(action);
        }
        catch (Exception ex)
        {
            return ErrorJson(ex.Message);
        }
    }

    public async Task<string> DelegateAgentTask(
        string? sessionId,
        string targetAgentReference,
        string taskText,
        string? contextJson,
        bool waitForResponse,
        int timeoutSeconds,
        string? parentTaskId,
        string? correlationId,
        string? eventName)
    {
        try
        {
            var resolved = await ResolveCallerAsync(sessionId);

            if (resolved == null)
            {
                return ErrorJson("Not authorized for this request.");
            }

            var (userId, callerAgentId) = resolved.Value;
            var managementService = LazyServiceProvider.LazyGetRequiredService<IChatAgentManagementAppService>();
            var toAgentId = await managementService.ResolveAgentIdAsync(userId, targetAgentReference);

            if (toAgentId == callerAgentId)
            {
                return ErrorJson("An agent cannot delegate a task to itself.");
            }

            var taskService = LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>();
            var task = await taskService.CreateAsync(new CreateAgentTaskDto
            {
                OwnerUserId = userId,
                FromAgentId = callerAgentId,
                ToAgentId = toAgentId,
                ChatSessionId = Guid.TryParse(sessionId, out var sessionGuid) ? sessionGuid : null,
                ParentTaskId = Guid.TryParse(parentTaskId, out var parentGuid) ? parentGuid : null,
                CorrelationId = Guid.TryParse(correlationId, out var correlationGuid) ? correlationGuid : Guid.NewGuid(),
                TaskText = taskText,
                ContextJson = contextJson
            });

            var result = await DeliverAgentTaskAsync(task, waitForResponse, timeoutSeconds, eventName);

            return Serialize(result);
        }
        catch (Exception ex)
        {
            return ErrorJson(ex.Message);
        }
    }

    public async Task<string> PrepareAutomationDelegation(Guid targetAgentId, int depth)
    {
        try
        {
            var resolved = await ResolveCallerAsync(null);

            if (resolved == null)
            {
                return ErrorJson("Not authorized for this request.");
            }

            var (userId, callerAgentId) = resolved.Value;
            var (target, automations, _) = await ResolveDelegationTargetAsync(userId, callerAgentId, targetAgentId, depth);

            return Serialize(
                new AutomationDelegationResult
                {
                    Success = true,
                    TargetAgentId = target.Id,
                    TargetAgentName = target.Name,
                    Runs = automations
                        .Select(
                            x => new AutomationDelegationRun
                            {
                                AutomationId = x.Id,
                                AutomationName = x.Name,
                                RunId = Guid.NewGuid()
                            }
                        )
                        .ToList()
                }
            );
        }
        catch (Exception ex)
        {
            return ErrorJson(ex.Message);
        }
    }

    public async Task<string> DelegateAutomationStepTask(
        Guid targetAgentId,
        string taskText,
        string runsJson,
        int depth,
        int timeoutSeconds)
    {
        var preparedRuns = ParseDelegationRuns(runsJson);

        try
        {
            var resolved = await ResolveCallerAsync(null);

            if (resolved == null)
            {
                return ErrorJson("Not authorized for this request.");
            }

            var (userId, callerAgentId) = resolved.Value;
            var (target, automations, connectionId) = await ResolveDelegationTargetAsync(userId, callerAgentId, targetAgentId, depth);
            var runs = ResolveDelegationRuns(automations, preparedRuns);

            var callerAgent = await LazyServiceProvider.LazyGetRequiredService<IRepository<Agent, Guid>>()
                .FindAsync(callerAgentId);

            var eventData = new Dictionary<string, string?>
            {
                ["TaskText"] = taskText,
                ["FromAgentId"] = callerAgentId.ToString(),
                ["FromAgentName"] = callerAgent?.Name ?? string.Empty,
                ["Depth"] = depth.ToString(),
                ["RunIds"] = Serialize(runs),
                ["NotifyOnComplete"] = bool.FalseString
            };

            var timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, AgentDelegationLimits.MaxTimeoutSeconds));
            var invokeTask = Clients.Client(connectionId)
                .InvokeAsync<List<Dictionary<string, object?>>>(
                    "ProcessEventTriggeredAutomations",
                    "AgentTaskReceived",
                    eventData,
                    CancellationToken.None
                );

            if (await Task.WhenAny(invokeTask, Task.Delay(timeout)) != invokeTask)
            {
                await CancelRunsAsync(connectionId, runs.Select(x => x.RunId));

                return Serialize(
                    CreateDelegationResult(
                        target,
                        runs,
                        timedOut: true,
                        error: Localizer["DelegateTimedOut", target.Name, timeout.TotalSeconds]
                    )
                );
            }

            List<Dictionary<string, object?>>? results;

            try
            {
                results = await invokeTask;
            }
            catch (Exception ex)
            {
                await CancelRunsAsync(connectionId, runs.Select(x => x.RunId));

                return Serialize(CreateDelegationResult(target, runs, error: ex.Message));
            }

            if (results == null || results.Count == 0)
            {
                return Serialize(CreateDelegationResult(target, runs, error: Localizer["DelegateTargetHasNoTaskAutomation", target.Name]));
            }

            var resultTexts = results
                .Select(x => GetDictionaryString(x, "result"))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();
            var success = results.All(x => GetDictionaryBool(x, "success"));
            var firstError = results
                .Select(x => GetDictionaryString(x, "message"))
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

            var result = CreateDelegationResult(target, runs, error: success ? null : firstError);
            result.Success = success;
            result.Result = string.Join("\n\n", resultTexts);

            return Serialize(result);
        }
        catch (Exception ex)
        {
            return ErrorJson(ex.Message);
        }
    }

    public async Task<AgentStepDispatchResultDto> ExecuteStep(
        AgentStepDispatchDto input,
        CancellationToken cancellationToken = default)
    {
        if (input?.Step == null)
        {
            return AgentStepDispatchResultDto.CreateError(Guid.Empty, Localizer["ExecuteStepInvalidPayload"]);
        }

        try
        {
            var resolved = await ResolveCallerAsync(null);

            if (resolved == null)
            {
                return AgentStepDispatchResultDto.CreateError(input.RunId, Localizer["AgentClientNotAuthorized"]);
            }

            var (userId, callerAgentId) = resolved.Value;
            var target = await LazyServiceProvider.LazyGetRequiredService<IAgentDelegationTargetResolver>()
                .ResolveTargetAsync(userId, input.TargetAgentId);
            var connectionId = _connectionManager.GetConnectionId(target.Id);

            if (connectionId == null)
            {
                return AgentStepDispatchResultDto.CreateError(
                    input.RunId,
                    Localizer["ExecuteStepTargetOffline", target.Name]
                );
            }

            input.SourceAgentId = callerAgentId;

            if (input.RunId == Guid.Empty)
            {
                input.RunId = Guid.NewGuid();
            }

            var timeout = TimeSpan.FromSeconds(Math.Clamp(input.TimeoutSeconds, 1, AgentDelegationLimits.MaxTimeoutSeconds));

            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);

            try
            {
                return await Clients.Client(connectionId)
                           .InvokeAsync<AgentStepDispatchResultDto>("ExecuteStep", input, timeoutSource.Token)
                       ?? AgentStepDispatchResultDto.CreateError(input.RunId, Localizer["ExecuteStepEmptyResponse", target.Name]);
            }
            catch (OperationCanceledException)
            {
                await CancelRunsAsync(connectionId, [input.RunId]);

                return cancellationToken.IsCancellationRequested
                    ? AgentStepDispatchResultDto.CreateError(input.RunId, Localizer["ExecuteStepCancelled", target.Name], AgentRunStatus.Cancelled)
                    : AgentStepDispatchResultDto.CreateError(input.RunId, Localizer["ExecuteStepTimedOut", target.Name, timeout.TotalSeconds], AgentRunStatus.TimedOut);
            }
        }
        catch (Exception ex)
        {
            return AgentStepDispatchResultDto.CreateError(input.RunId, ex.Message);
        }
    }

    public async Task<string> CancelAgentRuns(Guid targetAgentId, string runsJson)
    {
        try
        {
            var resolved = await ResolveCallerAsync(null);

            if (resolved == null)
            {
                return ErrorJson("Not authorized for this request.");
            }

            var (userId, _) = resolved.Value;
            var target = await LazyServiceProvider.LazyGetRequiredService<IAgentDelegationTargetResolver>()
                .ResolveTargetAsync(userId, targetAgentId);
            var connectionId = _connectionManager.GetConnectionId(target.Id);

            if (connectionId == null)
            {
                return Serialize(new { cancelled = 0 });
            }

            var runIds = ParseDelegationRuns(runsJson).Select(x => x.RunId).Distinct().ToList();

            await CancelRunsAsync(connectionId, runIds);

            return Serialize(new { cancelled = runIds.Count });
        }
        catch (Exception ex)
        {
            return ErrorJson(ex.Message);
        }
    }

    private async Task<(Agent Target, List<Automation> Automations, string ConnectionId)> ResolveDelegationTargetAsync(
        Guid userId,
        Guid callerAgentId,
        Guid targetAgentId,
        int depth)
    {
        if (targetAgentId == callerAgentId)
        {
            throw new UserFriendlyException(Localizer["AgentTaskSelfDelegationNotAllowed"]);
        }

        if (depth > AgentDelegationLimits.MaxDepth)
        {
            throw new UserFriendlyException(Localizer["AgentTaskMaxDepthExceeded", AgentDelegationLimits.MaxDepth]);
        }

        var resolver = LazyServiceProvider.LazyGetRequiredService<IAgentDelegationTargetResolver>();
        var target = await resolver.ResolveTargetAsync(userId, targetAgentId);
        var connectionId = _connectionManager.GetConnectionId(targetAgentId)
                           ?? throw new UserFriendlyException(Localizer["DelegateTargetOffline", target.Name]);
        var automations = await resolver.GetTaskReceivedAutomationsAsync(targetAgentId);

        if (automations.Count == 0)
        {
            throw new UserFriendlyException(Localizer["DelegateTargetHasNoTaskAutomation", target.Name]);
        }

        return (target, automations, connectionId);
    }

    private static List<AutomationDelegationRun> ResolveDelegationRuns(
        List<Automation> automations,
        List<AutomationDelegationRun> preparedRuns)
    {
        var preparedRunIds = preparedRuns
            .GroupBy(x => x.AutomationId)
            .ToDictionary(x => x.Key, x => x.First().RunId);

        return automations
            .Select(
                x => new AutomationDelegationRun
                {
                    AutomationId = x.Id,
                    AutomationName = x.Name,
                    RunId = preparedRunIds.GetValueOrDefault(x.Id, Guid.NewGuid())
                }
            )
            .ToList();
    }

    private static List<AutomationDelegationRun> ParseDelegationRuns(string? runsJson)
    {
        if (string.IsNullOrWhiteSpace(runsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<AutomationDelegationRun>>(runsJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static AutomationDelegationResult CreateDelegationResult(
        Agent target,
        List<AutomationDelegationRun> runs,
        bool timedOut = false,
        string? error = null) =>
        new()
        {
            TimedOut = timedOut,
            ErrorMessage = error,
            TargetAgentId = target.Id,
            TargetAgentName = target.Name,
            Runs = runs
        };

    private async Task CancelRunsAsync(string connectionId, IEnumerable<Guid> runIds)
    {
        foreach (var runId in runIds.Distinct())
        {
            try
            {
                await Clients.Client(connectionId).SendAsync("CancelAgentRuns", runId, CancellationToken.None);
            }
            catch
            {
                // ignore
            }
        }
    }

    public async Task MarkAgentTaskRunning(string taskId)
    {
        try
        {
            var task = await GetTaskForCallerAsync(taskId);

            if (task == null)
            {
                return;
            }

            await LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>()
                .MarkRunningAsync(task.Id, task.OwnerUserId);
        }
        catch
        {
            // ignore
        }
    }

    public async Task CompleteAgentTask(string taskId, bool success, string? result, string? errorMessage)
    {
        try
        {
            var task = await GetTaskForCallerAsync(taskId);

            if (task == null)
            {
                return;
            }

            var completed = await LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>()
                .CompleteAsync(task.Id, task.OwnerUserId, success, result, errorMessage);

            if (task.ChatSessionId.HasValue)
            {
                var prompt = success
                    ? $"[Agent task completed]\nTask: {task.TaskText}\nResult from {completed.ToAgentName}:\n{result}\nBriefly report the result to the user."
                    : $"[Agent task failed]\nTask: {task.TaskText}\nError from {completed.ToAgentName}: {errorMessage}\nInform the user about the failure.";

                await _chatService.SendChatMessageAsync(task.FromAgentId, task.ChatSessionId.Value, prompt, null, null);
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task<object> DeliverAgentTaskAsync(
        AgentTaskDto task,
        bool waitForResponse,
        int timeoutSeconds,
        string? eventName)
    {
        var validEventName = eventName is "AgentMessageReceived" ? "AgentMessageReceived" : "AgentTaskReceived";
        var connectionId = _connectionManager.GetConnectionId(task.ToAgentId);
        var taskService = LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>();

        if (connectionId == null)
        {
            return new
            {
                taskId = task.Id,
                status = task.Status.ToString(),
                queued = true,
                message = $"Target agent '{task.ToAgentName}' is offline. The task was queued and will be delivered when it connects."
            };
        }

        var eventData = new Dictionary<string, string?>
        {
            ["TaskId"] = task.Id.ToString(),
            ["CorrelationId"] = task.CorrelationId.ToString(),
            ["FromAgentId"] = task.FromAgentId.ToString(),
            ["FromAgentName"] = task.FromAgentName ?? string.Empty,
            ["TaskText"] = task.TaskText,
            ["ContextJson"] = task.ContextJson ?? string.Empty,
            ["ChatSessionId"] = task.ChatSessionId?.ToString() ?? string.Empty,
            ["ParentTaskId"] = task.ParentTaskId?.ToString() ?? string.Empty,
            ["Depth"] = task.Depth.ToString(),
            ["NotifyOnComplete"] = (!waitForResponse).ToString()
        };

        if (!waitForResponse)
        {
            await Clients.Client(connectionId).SendAsync("ProcessEventTriggeredAutomations", validEventName, eventData, CancellationToken.None);
            await taskService.MarkDeliveredAsync(task.Id, task.OwnerUserId);

            return new
            {
                taskId = task.Id,
                status = nameof(AgentTaskStatus.Delivered),
                queued = false,
                message = $"Task delivered to '{task.ToAgentName}'. You will be notified in this chat when it completes."
            };
        }

        var timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 10, 600));
        var invokeTask = Clients.Client(connectionId)
            .InvokeAsync<List<Dictionary<string, object?>>>("ProcessEventTriggeredAutomations", validEventName, eventData, CancellationToken.None);

        var completedTask = await Task.WhenAny(invokeTask, Task.Delay(timeout));

        if (completedTask != invokeTask)
        {
            await taskService.CompleteAsync(task.Id, task.OwnerUserId, false, null, $"Timed out after {timeout.TotalSeconds:0}s waiting for the target agent.");

            return new
            {
                taskId = task.Id,
                status = nameof(AgentTaskStatus.TimedOut),
                queued = false,
                message = $"Timed out after {timeout.TotalSeconds:0}s waiting for '{task.ToAgentName}'."
            };
        }

        List<Dictionary<string, object?>>? results;

        try
        {
            results = await invokeTask;
        }
        catch (Exception ex)
        {
            await taskService.CompleteAsync(task.Id, task.OwnerUserId, false, null, ex.Message);

            return new
            {
                taskId = task.Id,
                status = nameof(AgentTaskStatus.Failed),
                queued = false,
                error = ex.Message
            };
        }

        if (results == null || results.Count == 0)
        {
            var error = $"Target agent '{task.ToAgentName}' has no enabled automation listening for event '{validEventName}'.";

            await taskService.CompleteAsync(task.Id, task.OwnerUserId, false, null, error);

            return new
            {
                taskId = task.Id,
                status = nameof(AgentTaskStatus.Failed),
                queued = false,
                error
            };
        }

        var resultTexts = results
            .Select(x => GetDictionaryString(x, "result"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        var success = results.All(x => GetDictionaryBool(x, "success"));
        var resultText = string.Join("\n\n", resultTexts);
        var firstError = results.Select(x => GetDictionaryString(x, "message")).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

        await taskService.CompleteAsync(task.Id, task.OwnerUserId, success, resultText, success ? null : firstError);

        return new
        {
            taskId = task.Id,
            status = success ? nameof(AgentTaskStatus.Completed) : nameof(AgentTaskStatus.Failed),
            queued = false,
            result = resultText,
            error = success ? null : firstError
        };
    }

    private async Task FlushPendingAgentTasksAsync(Guid agentId)
    {
        try
        {
            var agentRepository = LazyServiceProvider.LazyGetRequiredService<IRepository<Agent, Guid>>();
            var agent = await agentRepository.FindAsync(agentId);

            if (agent == null)
            {
                return;
            }

            var taskService = LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>();
            var tasks = await taskService.GetUndeliveredForAgentAsync(agent.UserId, agentId);

            foreach (var task in tasks.Where(x => x.Status == AgentTaskStatus.Pending))
            {
                await DeliverAgentTaskAsync(task, waitForResponse: false, timeoutSeconds: 120, eventName: "AgentTaskReceived");
            }
        }
        catch
        {
            // ignore
        }
    }

    private async Task<AgentTaskDto?> GetTaskForCallerAsync(string taskId)
    {
        if (!Guid.TryParse(taskId, out var taskGuid))
        {
            return null;
        }

        var info = _connectionManager.GetUserAndAgentId(Context.ConnectionId);

        if (info?.AgentId == null)
        {
            return null;
        }

        var repository = LazyServiceProvider.LazyGetRequiredService<IRepository<AgentTask, Guid>>();
        var task = await repository.FindAsync(taskGuid);

        if (task == null || task.ToAgentId != info.Value.AgentId)
        {
            return null;
        }

        var taskService = LazyServiceProvider.LazyGetRequiredService<IAgentTaskAppService>();

        return await taskService.GetAsync(task.Id, task.OwnerUserId);
    }

    protected virtual async Task<(Guid UserId, Guid AgentId)?> ResolveCallerAsync(string? sessionId)
    {
        var info = _connectionManager.GetUserAndAgentId(Context.ConnectionId);

        if (info?.AgentId == null)
        {
            return null;
        }

        var callerAgentId = info.Value.AgentId;
        var userId = await LazyServiceProvider.LazyGetRequiredService<ChatCallerResolver>()
            .ResolveUserIdAsync(callerAgentId, sessionId);

        return userId.HasValue ? (userId.Value, callerAgentId) : null;
    }

    private async Task<List<ManagedAgentSummaryDto>> EnrichAsync(List<ManagedAgentSummaryDto> summaries, Guid userId)
    {
        var activities = summaries.ToDictionary(x => x.Id, x => _activityRegistry.Get(x.Id));
        var sessionIds = activities.Values
            .Select(x => x?.ChatSessionId)
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var ownSessionIds = sessionIds.Count == 0
            ? []
            : (await LazyServiceProvider.LazyGetRequiredService<IRepository<ChatSession, Guid>>()
                .GetListAsync(x => sessionIds.Contains(x.Id) && x.UserId == userId))
            .Select(x => x.Id)
            .ToList();

        foreach (var summary in summaries)
        {
            summary.IsOnline = _connectionManager.GetConnectionId(summary.Id) != null;

            if (activities[summary.Id] is not { } activity)
            {
                continue;
            }

            summary.ActivityState = activity.State;
            summary.ActivitySinceUtc = activity.SinceUtc;

            if (AgentActivityRedaction.CanSeeText(activity, ownSessionIds, isSharedAgent: false))
            {
                summary.ActivityTitle = activity.Title;
                summary.ActivityDetail = activity.Detail;
            }
        }

        return summaries;
    }

    private static JsonElement ParseJsonObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return JsonDocument.Parse("{}").RootElement.Clone();
        }

        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }

    private static string GetRequiredString(JsonElement parameters, string name) =>
        GetOptionalString(parameters, name) ?? throw new InvalidOperationException($"Parameter '{name}' is required.");

    private static string? GetOptionalString(JsonElement parameters, string name) =>
        parameters.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Guid GetRequiredGuid(JsonElement parameters, string name) =>
        Guid.TryParse(GetOptionalString(parameters, name), out var id)
            ? id
            : throw new InvalidOperationException($"Parameter '{name}' must be a valid GUID.");

    private static int GetInt(JsonElement parameters, string name, int defaultValue) =>
        parameters.TryGetProperty(name, out var value) && value.TryGetInt32(out var result) ? result : defaultValue;

    private static bool GetBool(JsonElement parameters, string name, bool defaultValue) =>
        parameters.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : defaultValue;

    private static string? GetDictionaryString(Dictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out var value) || value == null)
        {
            return null;
        }

        return value is JsonElement element
            ? element.ValueKind == JsonValueKind.String ? element.GetString() : element.GetRawText()
            : value.ToString();
    }

    private static bool GetDictionaryBool(Dictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out var value) || value == null)
        {
            return false;
        }

        return value switch
        {
            bool boolValue => boolValue,
            JsonElement element => element.ValueKind == JsonValueKind.True,
            _ => bool.TryParse(value.ToString(), out var parsed) && parsed
        };
    }

    private static string Serialize(object value) => JsonSerializer.Serialize(value, JsonOptions);

    private static string ErrorJson(string message) => Serialize(new { error = message });
}