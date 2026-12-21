using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using OmniAgent.ObjectExtending;
using Volo.Abp.DependencyInjection;
using Volo.Abp.IdentityModel;
using Volo.Abp.Localization;
using Volo.Abp.Timing;

namespace OmniAgent.Workers;

public class AgentRealTimeListenerManager : ITransientDependency
{
    private static readonly JsonSerializerOptions EventDataJsonOptions = new() { PropertyNameCaseInsensitive = true };

    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    private readonly IConfiguration _configuration;
    private readonly IIdentityModelAuthenticationService _authenticationService;
    private readonly AbpIdentityClientOptions _identityClientOptions;
    private readonly IClock _clock;

    private HubConnection? _hubConnection;
    private volatile bool _stopping;
    private readonly Dictionary<string, List<AutomationDto>> _eventTriggeredAutomations = new();
    private readonly List<AutomationDto> _manualAutomations = [];
    private readonly List<AutomationDto> _apiAutomations = [];
    private readonly List<IAgentEventSourcePlugin> _eventSourcePlugins = [];

    public AgentRealTimeListenerManager(
        IConfiguration configuration,
        IIdentityModelAuthenticationService authenticationService,
        IOptions<AbpIdentityClientOptions> identityClientOptions,
        IClock clock,
        IAbpLazyServiceProvider lazyServiceProvider)
    {
        _configuration = configuration;
        _authenticationService = authenticationService;
        _identityClientOptions = identityClientOptions.Value;
        _clock = clock;
        LazyServiceProvider = lazyServiceProvider;
    }

    internal CancellationToken StoppingToken { get; set; }

    private AgentWorker Worker => LazyServiceProvider.LazyGetRequiredService<AgentWorker>();

    public Dictionary<string, List<AutomationDto>> EventTriggeredAutomations => _eventTriggeredAutomations;

    public List<AutomationDto> ManualAutomations => _manualAutomations;

    public List<AutomationDto> ApiAutomations => _apiAutomations;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping = true;

        if (_hubConnection != null)
        {
            try
            {
                await _hubConnection.StopAsync(cancellationToken);
            }
            catch
            {
                // ignored
            }
        }

        foreach (var plugin in _eventSourcePlugins)
        {
            try
            {
                await plugin.StopListeningAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                await Worker.CreateAgentLogAsync(
                    L("AgentLog.ErrorStoppingPluginEventListener"),
                    p => p.AddProperty("PluginName", plugin.Definition.Name)
                        .AddProperty("Exception", ex.Message)
                );
            }
        }
    }

    public async Task StopPluginEventListenersAsync(CancellationToken cancellationToken)
    {
        foreach (var plugin in _eventSourcePlugins.ToList())
        {
            try
            {
                await plugin.StopListeningAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                await Worker.CreateAgentLogAsync(
                    L("AgentLog.ErrorStoppingPluginEventListener"),
                    p => p.AddProperty("PluginName", plugin.Definition.Name)
                        .AddProperty("Exception", ex.Message)
                );
            }
        }

        _eventSourcePlugins.Clear();
    }

    public async Task StartPluginEventListenersAsync(CancellationToken cancellationToken)
    {
        if (_hubConnection == null)
        {
            return;
        }

        try
        {
            var hubPublisher = new AgentHubEventPublisher(_hubConnection);

            var plugins = Worker.Kernel.Data.TryGetValue("Plugins", out var pluginsObj) && pluginsObj is List<IAgentKernelPlugin> pluginList
                ? pluginList
                : [];

            foreach (var plugin in plugins.OfType<IAgentEventSourcePlugin>())
            {
                if (_eventTriggeredAutomations.Count == 0
                    && plugin is not (AgentOmniManagerPlugin or AgentMessagingPlugin))
                {
                    continue;
                }

                try
                {
                    await plugin.StartListeningAsync(hubPublisher, cancellationToken);
                }
                catch (Exception ex)
                {
                    await Worker.CreateAgentLogAsync(
                        L("AgentLog.ErrorStartingPluginEventListener"),
                        p => p.AddProperty("PluginName", plugin.Definition.Name)
                            .AddProperty("Exception", ex.Message)
                    );
                    continue;
                }

                _eventSourcePlugins.Add(plugin);

                await Worker.CreateAgentLogAsync(
                    L("AgentLog.PluginEventListenerStarted"),
                    p => p.AddProperty("PluginName", plugin.Definition.Name)
                );
            }
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.ErrorStartingPluginEventListeners"),
                p => p.AddProperty("Exception", ex.Message)
            );
        }
    }

    public async Task InitializeRealTimeListenersAsync(CancellationToken cancellationToken)
    {
        try
        {
            var accessToken = await _authenticationService.GetAccessTokenAsync(_identityClientOptions.IdentityClients.GetOrDefault("Default")!);

            _hubConnection = new HubConnectionBuilder()
                .WithUrl(
                    _configuration["RemoteServices:Default:BaseUrl"]?.RemovePostFix("/") + _configuration["App:AgentHubPath"]?.EnsureStartsWith('/') + $"?agentId={Worker.Agent.Id}",
                    options =>
                    {
                        options.AccessTokenProvider = () => Task.FromResult(accessToken)!;
                        options.Headers[AgentClientConsts.HeaderName] = _configuration["Agent:ClientToken"] ?? string.Empty;
                    }
                )
                .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)])
                .Build();

            _hubConnection.Closed += async error =>
            {
                if (_stopping)
                {
                    return;
                }

                await Worker.CreateAgentLogAsync(
                    L("AgentLog.ConnectionClosed"),
                    p => p.AddProperty("Exception", error?.Message ?? "No error")
                );

                Environment.ExitCode = 1;
                LazyServiceProvider.LazyGetService<IHostApplicationLifetime>()?.StopApplication();
            };

            _hubConnection.On<Guid, Dictionary<string, string>?>(
                "ProcessManualAutomation",
                (automationId, parameters) =>
                {
                    Task.Run(
                        async () =>
                        {
                            var automation = _manualAutomations.FirstOrDefault(g => g.Id == automationId);

                            try
                            {
                                if (automation == null)
                                {
                                    await Worker.CreateAgentLogAsync(
                                        L("AgentLog.ManualAutomationNotFound"),
                                        p => p.AddProperty("AutomationId", automationId)
                                    );
                                    return;
                                }

                                var context = CreateContext(automation);

                                if (parameters is { Count: > 0 })
                                {
                                    foreach (var kvp in parameters)
                                    {
                                        context.UserContext[kvp.Key] = kvp.Value;
                                    }
                                }

                                await Worker.EnqueueAutomationAsync(context, StoppingToken);
                            }
                            catch (Exception ex)
                            {
                                await Worker.CreateAgentLogAsync(
                                    L("AgentLog.ErrorProcessingManualAutomation"),
                                    p => p.AddProperty("AutomationName", automation?.Name ?? automationId.ToString())
                                        .AddProperty("Exception", ex.Message)
                                );
                            }
                        },
                        StoppingToken
                    );
                }
            );

            _hubConnection.On<Guid, Dictionary<string, string>?, Dictionary<string, object?>>(
                "ProcessApiAutomation",
                (automationId, parameters) =>
                {
                    return Task.Run(
                        async () =>
                        {
                            var automation = _apiAutomations.FirstOrDefault(g => g.Id == automationId);

                            try
                            {
                                if (automation == null)
                                {
                                    return new Dictionary<string, object?>
                                    {
                                        ["Success"] = false,
                                        ["Error"] = "API automation not found",
                                        ["AutomationId"] = automationId
                                    };
                                }

                                var context = CreateContext(automation);

                                if (parameters is { Count: > 0 })
                                {
                                    foreach (var param in parameters)
                                    {
                                        context.UserContext[param.Key] = param.Value;
                                    }
                                }

                                var executionResult = await Worker.EnqueueAutomationAsync(context, StoppingToken);

                                return new Dictionary<string, object?>
                                {
                                    ["success"] = executionResult.Success,
                                    ["result"] = executionResult.Success ? executionResult.StepResults.LastOrDefault(r => r.Success && !string.IsNullOrWhiteSpace(r.Result))?.Result : null
                                };
                            }
                            catch (Exception ex)
                            {
                                await Worker.CreateAgentLogAsync(
                                    L("AgentLog.ErrorProcessingApiAutomation"),
                                    p => p.AddProperty("AutomationName", automation?.Name ?? automationId.ToString())
                                        .AddProperty("Exception", ex.Message)
                                );

                                return new Dictionary<string, object?>
                                {
                                    ["success"] = false,
                                    ["error"] = ex.Message,
                                    ["automationId"] = automationId,
                                    ["automationName"] = automation?.Name
                                };
                            }
                        },
                        StoppingToken
                    );
                }
            );

            _hubConnection.On<string, Dictionary<string, string?>, List<Dictionary<string, object?>>?>(
                "ProcessEventTriggeredAutomations",
                (eventName, eventData) =>
                {
                    return Task.Run(
                        async () =>
                        {
                            if (!_eventTriggeredAutomations.TryGetValue(eventName, out var automationsForEvent))
                            {
                                return null;
                            }

                            try
                            {
                                if (eventData.TryGetValue("TaskId", out var markTaskId) && !string.IsNullOrWhiteSpace(markTaskId))
                                {
                                    try
                                    {
                                        await _hubConnection!.SendAsync("MarkAgentTaskRunning", markTaskId, StoppingToken);
                                    }
                                    catch
                                    {
                                        // ignore
                                    }
                                }

                                var delegatedRunIds = ParseDelegatedRunIds(eventData);

                                var tasks = automationsForEvent
                                    .Where(automation => delegatedRunIds.Count == 0 || delegatedRunIds.ContainsKey(automation.Id))
                                    .Select(
                                        automation =>
                                        {
                                            var context = CreateContext(automation);
                                            context.GlobalContext["EventName"] = eventName;
                                            context.GlobalContext["EventData"] = eventData;

                                            if (delegatedRunIds.TryGetValue(automation.Id, out var delegatedRunId))
                                            {
                                                context.RunId = delegatedRunId;
                                            }

                                            return Worker.EnqueueAutomationAsync(context, StoppingToken);
                                        }
                                    )
                                    .ToList();

                                var automationResults = (await Task.WhenAll(tasks)).ToList();

                                if (eventData.TryGetValue("TaskId", out var completeTaskId)
                                    && !string.IsNullOrWhiteSpace(completeTaskId)
                                    && eventData.TryGetValue("NotifyOnComplete", out var notifyValue)
                                    && bool.TryParse(notifyValue, out var notifyOnComplete) && notifyOnComplete)
                                {
                                    try
                                    {
                                        var completedSuccess = automationResults.Count > 0 && automationResults.All(r => r.Success);
                                        var completedResult = automationResults.LastOrDefault(r => r.Success)?.StepResults.LastOrDefault(s => s.Success && !string.IsNullOrWhiteSpace(s.Result))?.Result;
                                        var completedError = automationResults.FirstOrDefault(r => !r.Success)?.Message;

                                        await _hubConnection!.SendAsync("CompleteAgentTask", completeTaskId, completedSuccess, completedResult, completedError, StoppingToken);
                                    }
                                    catch
                                    {
                                        // ignore
                                    }
                                }

                                return automationResults.Select(
                                        r => new Dictionary<string, object?>
                                        {
                                            ["success"] = r.Success,
                                            ["result"] = r.Success ? r.StepResults.LastOrDefault(s => s.Success && !string.IsNullOrWhiteSpace(s.Result))?.Result : null,
                                            ["message"] = r.Message
                                        }
                                    )
                                    .ToList();
                            }
                            catch (Exception ex)
                            {
                                await Worker.CreateAgentLogAsync(
                                    L("AgentLog.ErrorProcessingEventTriggeredAutomations"),
                                    p => p.AddProperty("EventName", eventName)
                                        .AddProperty("Exception", ex.Message)
                                );
                            }

                            return null;
                        },
                        StoppingToken
                    );
                }
            );

            _hubConnection.On<Guid, string?, Dictionary<string, string?>, Dictionary<string, string?>>(
                "RerunAutomation",
                (automationId, eventName, eventData, parameters) =>
                {
                    Task.Run(
                        async () =>
                        {
                            var automation = Worker.Agent.Automations.FirstOrDefault(g => g.Id == automationId && g.IsActive);

                            try
                            {
                                if (automation == null)
                                {
                                    await Worker.CreateAgentLogAsync(
                                        L("AgentLog.ManualAutomationNotFound"),
                                        p => p.AddProperty("AutomationId", automationId)
                                    );
                                    return;
                                }

                                var context = CreateContext(automation);

                                if (!string.IsNullOrEmpty(eventName))
                                {
                                    context.GlobalContext["EventName"] = eventName;
                                    context.GlobalContext["EventData"] = eventData;
                                }

                                foreach (var param in parameters)
                                {
                                    context.UserContext[param.Key] = param.Value;
                                }

                                await Worker.EnqueueAutomationAsync(context, StoppingToken);
                            }
                            catch (Exception ex)
                            {
                                await Worker.CreateAgentLogAsync(
                                    L("AgentLog.ErrorProcessingManualAutomation"),
                                    p => p.AddProperty("AutomationName", automation?.Name ?? automationId.ToString())
                                        .AddProperty("Exception", ex.Message)
                                );
                            }
                        },
                        StoppingToken
                    );
                }
            );

            _hubConnection.On<Guid, string?, Dictionary<string, string?>, Dictionary<string, string?>, Guid, List<AutomationStepResumeData>>(
                "ResumeAutomation",
                (automationId, eventName, eventData, parameters, parentRunId, steps) =>
                {
                    Task.Run(
                        async () =>
                        {
                            var automation = Worker.Agent.Automations.FirstOrDefault(g => g.Id == automationId && g.IsActive);

                            try
                            {
                                if (automation == null)
                                {
                                    await Worker.CreateAgentLogAsync(
                                        L("AgentLog.ManualAutomationNotFound"),
                                        p => p.AddProperty("AutomationId", automationId)
                                    );
                                    return;
                                }

                                var context = CreateContext(automation);

                                // The parent run is linked through the stored trigger data, which is an existing JSON field.
                                // It is added first so a run with the maximum number of trigger entries cannot truncate it.
                                var triggerData = new Dictionary<string, string?> { [AgentRunTriggerKeys.ParentRunId] = parentRunId.ToString() };
                                foreach (var entry in eventData)
                                {
                                    triggerData[entry.Key] = entry.Value;
                                }

                                if (!string.IsNullOrEmpty(eventName))
                                {
                                    context.GlobalContext["EventName"] = eventName;
                                }

                                context.GlobalContext["EventData"] = triggerData;

                                foreach (var param in parameters)
                                {
                                    context.UserContext[param.Key] = param.Value;
                                }

                                foreach (var step in steps)
                                {
                                    context.AddResumedStepResult(
                                        step.Order,
                                        new StepExecutionResult
                                        {
                                            Success = step.Success,
                                            Result = step.Result,
                                            ErrorMessage = step.ErrorMessage,
                                            Duration = step.Duration,
                                            RetryCount = step.RetryCount,
                                            SideEffectCompleted = step.SideEffectCompleted
                                        }
                                    );
                                }

                                await Worker.EnqueueAutomationAsync(context, StoppingToken);
                            }
                            catch (Exception ex)
                            {
                                await Worker.CreateAgentLogAsync(
                                    L("AgentLog.ErrorProcessingManualAutomation"),
                                    p => p.AddProperty("AutomationName", automation?.Name ?? automationId.ToString())
                                        .AddProperty("Exception", ex.Message)
                                );
                            }
                        },
                        StoppingToken
                    );
                }
            );

            _hubConnection.On<Guid?>("CancelAgentRuns", runId => Worker.CancelRuns(runId));

            _hubConnection.On<AgentStepDispatchDto, AgentStepDispatchResultDto>(
                "ExecuteStep",
                dispatch => LazyServiceProvider.LazyGetRequiredService<DispatchedStepExecutor>()
                    .ExecuteAsync(dispatch, Worker.Kernel, Worker.Agent, StoppingToken)
            );

            _hubConnection.On<McpStdioTestDto, McpServerTestResultDto>(
                "TestMcpServer",
                input => LazyServiceProvider.LazyGetRequiredService<McpConnectionTester>().TestStdioAsync(input)
            );

            await _hubConnection.StartAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.FailedToInitializeRealTimeListeners"),
                p => p.AddProperty("Exception", ex.Message)
            );
        }
    }

    private AutomationExecutionContext CreateContext(AutomationDto automation) =>
        new()
        {
            Kernel = Worker.Kernel,
            Automation = automation,
            Agent = Worker.Agent,
            IsDryRun = automation.DryRun,
            ExecutionStartTime = _clock.Now
        };

    private static Dictionary<Guid, Guid> ParseDelegatedRunIds(Dictionary<string, string?> eventData)
    {
        if (!eventData.TryGetValue("RunIds", out var runIdsJson) || string.IsNullOrWhiteSpace(runIdsJson))
        {
            return [];
        }

        try
        {
            var runs = JsonSerializer.Deserialize<List<AutomationDelegationRun>>(runIdsJson, EventDataJsonOptions);

            return runs?
                .GroupBy(x => x.AutomationId)
                .ToDictionary(x => x.Key, x => x.First().RunId) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public async Task ReportActivityAsync(AgentActivityDto activity)
    {
        if (_hubConnection is not { State: HubConnectionState.Connected })
        {
            return;
        }

        try
        {
            activity.LastSeenUtc = DateTime.UtcNow;

            if (activity.SinceUtc == default)
            {
                activity.SinceUtc = activity.LastSeenUtc;
            }

            await _hubConnection.SendAsync("ReportAgentActivity", JsonSerializer.Serialize(activity));
        }
        catch
        {
            // ignore
        }
    }

    private string L(string name)
    {
        return new FixedLocalizableString(name).Value;
    }
}