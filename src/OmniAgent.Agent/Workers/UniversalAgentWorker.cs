using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using OmniAgent.Agent.Agents;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Planning;
using OmniAgent.Agents.Plugins;
using OmniAgent.Nodes;
using OmniAgent.ObjectExtending;
using Volo.Abp;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Data;
using Volo.Abp.Localization;
using Volo.Abp.Threading;
using Volo.Abp.Timing;

namespace OmniAgent.Workers;

public class UniversalAgentWorker : BackgroundWorkerBase
{
    private readonly IAgentAppService _agentAppService;
    private readonly INodeAppService _nodeAppService;
    private readonly NodeTokenProvider _nodeTokenProvider;
    private readonly AgentPluginManager _pluginManager;
    private readonly IAgentLogAppService _agentLogAppService;
    private readonly IAutomationAppService _agentAutomationAppService;
    private readonly IAutomationRunAppService _automationRunAppService;
    private readonly AutomationEscalationService _escalationService;
    private readonly IAutomationExecutionEngine _automationExecutionEngine;
    private readonly IAutomationPlanningService _planningService;
    private readonly AgentKernelBuilder _kernelBuilder;
    private readonly IConfiguration _configuration;
    private readonly IClock _clock;

    private AgentDto _agent = null!;
    private Kernel _kernel = null!;
    internal AgentDto Agent => _agent;

    internal Kernel Kernel => _kernel;

    internal CancellationToken WorkerStoppingToken => StoppingToken;

    private readonly UniversalAgentWorkerResourceGuard _resourceGuard;
    private readonly UniversalAgentWorkerAutomationScheduler _automationScheduler;
    private readonly UniversalAgentWorkerRealTimeListenerManager _realTimeListeners;
    private readonly UniversalAgentWorkerFileWatchManager _fileWatchManager;

    private readonly PriorityQueue<QueuedAutomation, int> _automationQueue = new();
    private readonly HashSet<Guid> _queuedAutomationIds = [];
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _runCancellations = new();
    private readonly List<Kernel> _retiredKernels = [];
    private int _activeAutomationCount;
    private readonly Lock _queueLock = new();
    private readonly SemaphoreSlim _signal = new(0);
    private Task? _queueProcessingTask;
    private readonly int _maxConcurrentAutomations;

    private Guid _agentId;
    private volatile bool _isPaused;
    private volatile string? _currentAutomationName;
    private Guid _currentAutomationId;
    private string? _configFingerprint;
    private AbpAsyncTimer? _reloadTimer;
    private AbpAsyncTimer? _heartbeatTimer;
    private string? _nodeToken;
    private bool _heartbeatFailureLogged;

    public UniversalAgentWorker(
        IAgentAppService agentAppService,
        INodeAppService nodeAppService,
        NodeTokenProvider nodeTokenProvider,
        AgentPluginManager pluginManager,
        IAgentLogAppService agentLogAppService,
        IAutomationAppService agentAutomationAppService,
        IAutomationRunAppService automationRunAppService,
        AutomationEscalationService escalationService,
        IAutomationExecutionEngine automationExecutionEngine,
        IAutomationPlanningService planningService,
        AgentKernelBuilder kernelBuilder,
        IConfiguration configuration,
        IClock clock,
        UniversalAgentWorkerResourceGuard resourceGuard,
        UniversalAgentWorkerAutomationScheduler automationScheduler,
        UniversalAgentWorkerRealTimeListenerManager realTimeListeners,
        UniversalAgentWorkerFileWatchManager fileWatchManager)
    {
        _agentAppService = agentAppService;
        _nodeAppService = nodeAppService;
        _nodeTokenProvider = nodeTokenProvider;
        _pluginManager = pluginManager;
        _agentLogAppService = agentLogAppService;
        _agentAutomationAppService = agentAutomationAppService;
        _automationRunAppService = automationRunAppService;
        _escalationService = escalationService;
        _automationExecutionEngine = automationExecutionEngine;
        _planningService = planningService;
        _kernelBuilder = kernelBuilder;
        _configuration = configuration;
        _clock = clock;

        _configuration.GetValue<int>("Agent:WorkerPeriod");
        _maxConcurrentAutomations = Math.Clamp(_configuration.GetValue<int>("Agent:MaxConcurrentAutomations"), 1, 20);

        _resourceGuard = resourceGuard;
        _automationScheduler = automationScheduler;
        _realTimeListeners = realTimeListeners;
        _fileWatchManager = fileWatchManager;
        _realTimeListeners.StoppingToken = StoppingToken;
    }

    public override async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var agentId = Guid.TryParse(_configuration["Agent:Id"], out var id) ? id : Guid.Empty;
        _agentId = agentId;
        _agent = await _agentAppService.GetForClientAsync(agentId);

        if (_agent.Status == AgentStatus.Suspended)
        {
            throw new Exception("Agent is suspended");
        }

        try
        {
            _nodeToken = await _nodeTokenProvider.GetAsync();
        }
        catch (Exception e)
        {
            await CreateAgentLogAsync(
                "Node enrollment failed",
                p => p.AddProperty("Exception", e.Message)
            );
        }

        if (!string.IsNullOrWhiteSpace(_nodeToken))
        {
            try
            {
                var nodeInfo = await _nodeAppService.RegisterNodeAsync(
                    new NodeRegisterDto
                    {
                        Token = _nodeToken,
                        Version = _configuration["Agent:Version"],
                        Capabilities = BuildCapabilities()
                    }
                );

                if (_agent.NodeId != nodeInfo.NodeId)
                {
                    await CreateAgentLogAsync(
                        $"Node registration mismatch: worker registered to node '{nodeInfo.NodeName}' ({nodeInfo.NodeId}) but agent is assigned to node {_agent.NodeId}."
                    );
                }
            }
            catch (Exception e)
            {
                await CreateAgentLogAsync(
                    "Node registration failed",
                    p => p.AddProperty("Exception", e.Message)
                );
            }
        }

        _isPaused = _agent.Status != AgentStatus.Running;

        RegisterAutomations(_agent);

        try
        {
            ProtectApprovalDirectories(_agent);
            _kernel = await _kernelBuilder.BuildKernelAsync(_agent, cancellationToken: cancellationToken);
            _kernel.FunctionInvocationFilters.Add(new ToolAuditFilter(_agentLogAppService, _agent.Id));
        }
        catch (Exception e)
        {
            await CreateAgentLogAsync(
                L("AgentLog.FailedToInitializeKernel"),
                p => p.AddProperty("Exception", e.Message)
            );
            throw;
        }

        await CreateAgentLogAsync($"Agent started with {_agent.Automations.Count(x => x.IsActive)} automations ({_automationScheduler.ScheduledAutomations.Count} scheduled, {_realTimeListeners.ManualAutomations.Count} manual, {_realTimeListeners.ApiAutomations.Count} api, {_realTimeListeners.EventTriggeredAutomations.Count} event-triggered, {_fileWatchManager.FileWatchAutomations.Count} file-watcher)");

        _configFingerprint = BuildFingerprint(_agent);

        await _fileWatchManager.StartAsync();

        await _realTimeListeners.InitializeRealTimeListenersAsync(cancellationToken);
        await _realTimeListeners.StartPluginEventListenersAsync(cancellationToken);

        _automationScheduler.StartTimer();

        _queueProcessingTask = Task.Run(ProcessQueueAsync, StoppingToken);

        var reloadPeriodSeconds = Math.Clamp(_configuration.GetValue<int?>("Agent:ReloadPeriodSeconds") ?? 30, 5, 3600);
        _reloadTimer = new AbpAsyncTimer
        {
            Period = reloadPeriodSeconds * 1000,
            Elapsed = async _ => await RefreshAgentAsync(StoppingToken)
        };
        _reloadTimer.Start(StoppingToken);

        if (!string.IsNullOrWhiteSpace(_nodeToken))
        {
            var heartbeatPeriodSeconds = Math.Clamp(_configuration.GetValue<int?>("Agent:HeartbeatPeriodSeconds") ?? 30, 10, 300);
            _heartbeatTimer = new AbpAsyncTimer
            {
                Period = heartbeatPeriodSeconds * 1000,
                Elapsed = async _ => await SendHeartbeatAsync()
            };
            _heartbeatTimer.Start(StoppingToken);
        }
    }

    private List<string> BuildCapabilities()
    {
        var capabilities = new List<string>
        {
            OperatingSystem.IsWindows() ? "os:windows" : OperatingSystem.IsLinux() ? "os:linux" : "os:other",
            $"arch:{System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}"
        };

        var pluginNames = _pluginManager.GetAllPluginDefinitions()
            .Select(x => x.Name.ToLowerInvariant())
            .ToList();

        if (pluginNames.Count == 0)
        {
            capabilities.Add("plugins:unknown");
        }
        else
        {
            capabilities.AddRange(pluginNames);
        }

        return capabilities;
    }

    private async Task SendHeartbeatAsync()
    {
        if (string.IsNullOrWhiteSpace(_nodeToken))
        {
            return;
        }

        try
        {
            await _nodeAppService.HeartbeatAsync(
                new NodeHeartbeatDto
                {
                    Token = _nodeToken,
                    Version = _configuration["Agent:Version"]
                }
            );

            _heartbeatFailureLogged = false;
        }
        catch (Exception e)
        {
            if (_heartbeatFailureLogged)
            {
                return;
            }

            _heartbeatFailureLogged = true;

            await CreateAgentLogAsync(
                "Node heartbeat failed",
                p => p.AddProperty("Exception", e.Message)
            );
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await StoppingTokenSource.CancelAsync();

        if (_queueProcessingTask != null)
        {
            try
            {
                await _queueProcessingTask;
            }
            catch
            {
                // ignored
            }
        }

        await DisposeCurrentAndRetiredKernelsAsync();

        _fileWatchManager.Stop();

        await _realTimeListeners.StopAsync(cancellationToken);

        _automationScheduler.StopTimer(cancellationToken);

        StoppingTokenSource.Dispose();
    }

    private async Task DisposeCurrentAndRetiredKernelsAsync()
    {
        List<Kernel> retiredKernels;

        using (_queueLock.EnterScope())
        {
            retiredKernels = [.. _retiredKernels];
            _retiredKernels.Clear();
        }

        foreach (var kernel in retiredKernels)
        {
            await AgentKernelBuilder.DisposeMcpClientsAsync(kernel);
        }

        if (_kernel != null)
        {
            await AgentKernelBuilder.DisposeMcpClientsAsync(_kernel);
        }
    }

    private async Task TryDisposeRetiredKernelsAsync()
    {
        List<Kernel> retiredKernels;

        using (_queueLock.EnterScope())
        {
            if (_activeAutomationCount > 0 || _automationQueue.Count > 0 || _retiredKernels.Count == 0)
            {
                return;
            }

            retiredKernels = [.. _retiredKernels];
            _retiredKernels.Clear();
        }

        foreach (var kernel in retiredKernels)
        {
            await AgentKernelBuilder.DisposeMcpClientsAsync(kernel);
        }
    }

    // Marks every approval folder before any tool can run, so the file plugins refuse to touch them.
    private static void ProtectApprovalDirectories(AgentDto agent)
    {
        foreach (var plugin in agent.Plugins)
        {
            LocalAccessGuard.ProtectApprovalDirectory(plugin.Configuration, writeMarker: true);
        }
    }

    private void RegisterAutomations(AgentDto agent)
    {
        foreach (var automation in agent.Automations)
        {
            if (!automation.IsActive)
            {
                continue;
            }

            switch (automation.Type)
            {
                case AutomationType.Scheduled:
                    _automationScheduler.AddScheduledAutomation(automation);
                    break;
                case AutomationType.Manual:
                    _realTimeListeners.ManualAutomations.Add(automation);
                    break;
                case AutomationType.Api:
                    _realTimeListeners.ApiAutomations.Add(automation);
                    break;
                case AutomationType.FileWatcher:
                    _fileWatchManager.FileWatchAutomations.Add(automation);
                    break;
                case AutomationType.EventTriggered:
                    if (string.IsNullOrEmpty(automation.TriggerEventName))
                    {
                        continue;
                    }

                    if (!_realTimeListeners.EventTriggeredAutomations.ContainsKey(automation.TriggerEventName))
                    {
                        _realTimeListeners.EventTriggeredAutomations[automation.TriggerEventName] = [];
                    }

                    _realTimeListeners.EventTriggeredAutomations[automation.TriggerEventName].Add(automation);
                    break;
            }
        }
    }

    private void ClearAutomationRegistrations()
    {
        _automationScheduler.ClearScheduledAutomations();
        _realTimeListeners.ManualAutomations.Clear();
        _realTimeListeners.ApiAutomations.Clear();
        _realTimeListeners.EventTriggeredAutomations.Clear();
        _fileWatchManager.Stop();
        _fileWatchManager.FileWatchAutomations.Clear();
    }

    private async Task RefreshAgentAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ReportCurrentActivityAsync();

            var freshAgent = await _agentAppService.GetForClientAsync(_agentId);
            var shouldPause = freshAgent.Status != AgentStatus.Running;
            var fingerprint = BuildFingerprint(freshAgent);

            if (shouldPause && !_isPaused)
            {
                _isPaused = true;
                await CreateAgentLogAsync($"Agent paused (status: {freshAgent.Status})");
            }
            else if (!shouldPause && _isPaused)
            {
                _isPaused = false;
                await CreateAgentLogAsync("Agent resumed");
            }

            if (fingerprint == _configFingerprint)
            {
                return;
            }

            _configFingerprint = fingerprint;
            _agent = freshAgent;

            ClearAutomationRegistrations();
            RegisterAutomations(_agent);

            ProtectApprovalDirectories(_agent);
            var newKernel = await _kernelBuilder.BuildKernelAsync(_agent, cancellationToken: cancellationToken);
            newKernel.FunctionInvocationFilters.Add(new ToolAuditFilter(_agentLogAppService, _agent.Id));

            using (_queueLock.EnterScope())
            {
                if (_kernel != null)
                {
                    _retiredKernels.Add(_kernel);
                }

                _kernel = newKernel;
            }

            await TryDisposeRetiredKernelsAsync();

            await _realTimeListeners.StopPluginEventListenersAsync(cancellationToken);
            await _realTimeListeners.StartPluginEventListenersAsync(cancellationToken);

            await _fileWatchManager.StartAsync();
            await CreateAgentLogAsync($"Agent configuration reloaded with {_agent.Automations.Count(x => x.IsActive)} automations");
        }
        catch (Exception ex)
        {
            try
            {
                await CreateAgentLogAsync($"Agent configuration reload failed: {ex.Message}");
            }
            catch
            {
                // ignore
            }
        }
    }

    private static string BuildFingerprint(AgentDto agent)
    {
        var sb = new StringBuilder();
        sb.Append(agent.Status).Append('|').Append(agent.Name).Append('|').Append(agent.AllowSkillProposals);

        if (agent.ModelConfig is { } modelConfig)
        {
            sb.Append('|').Append(modelConfig.ConcurrencyStamp);
        }

        foreach (var automation in agent.Automations.OrderBy(g => g.Id))
        {
            sb.Append('|').Append(automation.Id).Append(':').Append(automation.IsActive).Append(':').Append(automation.Type)
                .Append(':').Append(automation.Name).Append(':').Append(automation.Cron)
                .Append(':').Append(automation.TriggerEventName).Append(':').Append(automation.WatchPath).Append(':').Append(automation.WatchFilter)
                .Append(':').Append(automation.WatchChangeTypes).Append(':').Append(automation.IncludeSubdirectories);

            foreach (var step in automation.Steps.OrderBy(s => s.Order))
            {
                sb.Append('{').Append(step.Order).Append(':').Append(step.Name).Append(':').Append(step.Description)
                    .Append(':').Append(step.Action).Append(':').Append(step.ExecutionType);

                foreach (var param in step.Parameters)
                {
                    sb.Append('[').Append(param.Name).Append('=').Append(param.Value).Append(']');
                }

                sb.Append('}');
            }
        }

        foreach (var plugin in agent.Plugins.OrderBy(p => p.PluginName))
        {
            sb.Append('|').Append(plugin.PluginName).Append(':').Append(plugin.IsEnabled).Append(':').Append(plugin.ConcurrencyStamp);
        }

        foreach (var mcpServer in agent.McpServers.OrderBy(m => m.Id))
        {
            sb.Append('|').Append(mcpServer.Id).Append(':').Append(mcpServer.ConcurrencyStamp);
        }

        foreach (var skill in agent.Skills.OrderBy(s => s.SkillId))
        {
            sb.Append('|').Append(skill.SkillId).Append(':').Append(skill.Version);
        }

        return sb.ToString();
    }

    private async Task ProcessQueueAsync()
    {
        var activeTasks = new List<Task>();
        Task? signalTask = null;

        while (!StoppingToken.IsCancellationRequested)
        {
            activeTasks.RemoveAll(t => t.IsCompleted);

            while (activeTasks.Count < _maxConcurrentAutomations)
            {
                if (!_resourceGuard.AreResourcesAvailable())
                {
                    break;
                }

                QueuedAutomation? automation = null;
                using (_queueLock.EnterScope())
                {
                    if (_automationQueue.Count > 0)
                    {
                        automation = _automationQueue.Dequeue();
                        _activeAutomationCount++;
                    }
                }

                if (automation != null)
                {
                    activeTasks.Add(ProcessAutomationWrapperAsync(automation));
                }
                else
                {
                    break;
                }
            }

            signalTask ??= _signal.WaitAsync(StoppingToken);

            List<Task> waitingTasks = [signalTask];
            waitingTasks.AddRange(activeTasks);

            bool hasPendingItems;
            using (_queueLock.EnterScope())
            {
                hasPendingItems = _automationQueue.Count > 0;
            }

            if (hasPendingItems && activeTasks.Count < _maxConcurrentAutomations)
            {
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(5), StoppingToken);
                waitingTasks.Add(timeoutTask);
            }

            try
            {
                var completed = await Task.WhenAny(waitingTasks);

                if (completed == signalTask)
                {
                    signalTask = null;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        if (activeTasks.Count > 0)
        {
            await Task.WhenAll(activeTasks);
        }
    }

    private async Task ProcessAutomationWrapperAsync(QueuedAutomation automation)
    {
        try
        {
            var result = await ProcessAutomationAsync(automation.Context, automation.CancellationToken);
            automation.CompletionSource.TrySetResult(result);
        }
        catch (Exception ex)
        {
            automation.CompletionSource.TrySetException(ex);
        }

        if (_runCancellations.TryRemove(automation.Context.RunId, out var runCancellation))
        {
            runCancellation.Dispose();
        }

        using (_queueLock.EnterScope())
        {
            _activeAutomationCount--;

            if (automation.Context.Automation.Type == AutomationType.Scheduled)
            {
                _queuedAutomationIds.Remove(automation.Context.Automation.Id);
            }
        }

        await TryDisposeRetiredKernelsAsync();
    }

    internal virtual Task<AutomationExecutionResult> EnqueueAutomationAsync(AutomationExecutionContext context, CancellationToken cancellationToken)
    {
        if (_isPaused)
        {
            return Task.FromResult(AutomationExecutionResult.CreateFailure([], "Agent is stopped."));
        }

        var tcs = new TaskCompletionSource<AutomationExecutionResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        using (_queueLock.EnterScope())
        {
            if (context.Automation.Type == AutomationType.Scheduled)
            {
                if (!_queuedAutomationIds.Add(context.Automation.Id))
                {
                    return Task.FromResult(AutomationExecutionResult.CreateFailure([], "Scheduled automation is already queued or running."));
                }
            }

            if (_kernel != null)
            {
                context.Kernel = _kernel;
            }

            var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _runCancellations[context.RunId] = runCancellation;

            var queuedAutomation = new QueuedAutomation
            {
                Context = context,
                CompletionSource = tcs,
                CancellationToken = runCancellation.Token
            };

            var priority = (int) context.Automation.Priority;
            _automationQueue.Enqueue(queuedAutomation, -priority);
        }

        _signal.Release();
        return tcs.Task;
    }

    internal void CancelRuns(Guid? runId)
    {
        var runCancellations = runId.HasValue
            ? _runCancellations.Where(x => x.Key == runId.Value)
            : _runCancellations;

        foreach (var (_, runCancellation) in runCancellations)
        {
            try
            {
                runCancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // ignore
            }
        }
    }

    private async Task<AutomationExecutionResult> ProcessAutomationAsync(AutomationExecutionContext context, CancellationToken cancellationToken)
    {
        if (context.Automation.Status == AutomationStatus.AwaitingPlanApproval)
        {
            await CreateAgentLogAsync(
                L("AgentLog.AutomationPlanAwaitingApproval"),
                p => p.AddProperty("AutomationName", context.Automation.Name)
            );

            return AutomationExecutionResult.CreateFailure([], "The plan is waiting for the owner's approval.");
        }

        if (context.Automation.Steps.Count == 0)
        {
            return await DraftPlanAsync(context, cancellationToken);
        }

        if (context.Automation.Type != AutomationType.Scheduled)
        {
            context.Automation = context.Automation.Clone();
        }

        if (context.Automation.Type is AutomationType.Scheduled or AutomationType.Manual)
        {
            await UpdateAutomationStatusAsync(context.Automation.Id, AutomationStatus.InProgress);
            context.Automation.Status = AutomationStatus.InProgress;
        }

        _currentAutomationName = context.Automation.Name;
        _currentAutomationId = context.Automation.Id;
        await ReportCurrentActivityAsync();

        await ReportRunAsync(AutomationRunReport.CreateStarted(context));

        using var heartbeatCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var heartbeatTask = HeartbeatRunAsync(context.RunId, heartbeatCancellation.Token);

        AutomationExecutionResult executionResult;

        try
        {
            executionResult = await _automationExecutionEngine.ExecuteAutomationAsync(context, cancellationToken);
        }
        catch (Exception ex)
        {
            var failedRun = AutomationRunReport.CreateStarted(context);
            failedRun.Status = AutomationRunStatus.Failed;
            failedRun.EndTime = _clock.Now;
            failedRun.ErrorMessage = ex.Message;
            await ReportRunAsync(failedRun);

            throw;
        }
        finally
        {
            await heartbeatCancellation.CancelAsync();
            await heartbeatTask;
        }

        _currentAutomationName = null;
        _currentAutomationId = Guid.Empty;
        await ReportCurrentActivityAsync();

        await HandleRunReportAsync(
            context,
            await ReportRunAsync(AutomationRunReport.CreateFinished(context, executionResult))
        );

        var finalStatus = executionResult.Success
            ? AutomationStatus.Completed
            : AutomationStatus.Failed;

        if (executionResult.Success && context.Automation.Type == AutomationType.Scheduled && _automationScheduler.ShouldScheduleNextExecution(context.Automation))
        {
            finalStatus = AutomationStatus.Pending;
        }

        if (context.Automation.Type is AutomationType.Scheduled or AutomationType.Manual)
        {
            var now = _clock.Now;
            await _agentAutomationAppService.UpdateAutomationForClientAsync(
                new AutomationUpdateForClientDto
                {
                    Id = context.Automation.Id,
                    Status = finalStatus,
                    LastExecution = now,
                    NextExecution = _automationScheduler.CalculateNextExecution(context.Automation, now)
                }
            );

            context.Automation.Status = finalStatus;
            context.Automation.LastExecution = now;
            context.Automation.NextExecution = _automationScheduler.CalculateNextExecution(context.Automation, now);
        }

        if (executionResult.StepResults.All(r => r.Skipped))
        {
            return executionResult;
        }

        await CreateAgentLogAsync(
            executionResult.Success ? L("AgentLog.AutomationExecutionCompleted") : L("AgentLog.AutomationExecutionFailed"),
            p => p.AddProperty("AutomationName", context.Automation.Name)
                .AddProperty("CompletedSteps", executionResult.CompletedSteps)
                .AddProperty("TotalSteps", executionResult.TotalSteps)
                .AddProperty("TotalAIInteractions", context.TotalAIInteractions)
                .AddProperty("TotalToolCalls", context.TotalToolCalls)
                .AddProperty("Duration", executionResult.TotalDuration.TotalMilliseconds)
                .AddProperty("Message", executionResult.Message)
                .If(context.Automation.DryRun, x => x.AddProperty("DryRun", true))
        );

        return executionResult;
    }

    private async Task<AutomationExecutionResult> DraftPlanAsync(AutomationExecutionContext context, CancellationToken cancellationToken)
    {
        try
        {
            context.Automation.Steps = await _planningService.GenerateStepsAsync(
                context.Automation.Description,
                context.Automation.Type,
                context.Automation.StepMode,
                context.Automation.TriggerEventName,
                _agent,
                context.Automation.ExtraProperties,
                cancellationToken
            );

            if (context.Automation.Steps.Count == 0)
            {
                throw new UserFriendlyException("The planner did not return any steps");
            }
        }
        catch (UserFriendlyException e)
        {
            await CreateAgentLogAsync(
                L("AgentLog.AutomationPlanRejected"),
                p => p.AddProperty("AutomationName", context.Automation.Name).AddProperty("Reason", e.Message)
            );

            return AutomationExecutionResult.CreateFailure([], e.Message);
        }

        context.Automation.Status = AutomationStatus.AwaitingPlanApproval;

        await _agentAutomationAppService.UpdateAutomationForClientAsync(
            new AutomationUpdateForClientDto
            {
                Id = context.Automation.Id,
                Status = AutomationStatus.AwaitingPlanApproval,
                Steps = ToUpdateDtos(context.Automation.Steps)
            }
        );

        await CreateAgentLogAsync(
            L("AgentLog.AutomationPlanAwaitingApproval"),
            p => p.AddProperty("AutomationName", context.Automation.Name)
        );

        return AutomationExecutionResult.CreateFailure([], "The plan was drafted and is waiting for the owner's approval.");
    }

    private static List<AutomationStepUpdateForClientDto> ToUpdateDtos(IEnumerable<AutomationStepDto> steps) =>
    [
        .. steps.Select(
            s => new AutomationStepUpdateForClientDto
            {
                Order = s.Order,
                Name = s.Name,
                Description = s.Description,
                Action = s.Action,
                Parameters = s.Parameters,
                Dependencies = s.Dependencies,
                ExecutionType = s.ExecutionType,
                ForEachItems = s.ForEachItems,
                Condition = s.Condition,
                IsConditionAIAssisted = s.IsConditionAIAssisted,
                TimeoutSeconds = s.TimeoutSeconds,
                ErrorPolicy = s.ErrorPolicy,
                CompensateStepOrder = s.CompensateStepOrder
            }
        )
    ];

    private async Task<AutomationRunReportResultDto?> ReportRunAsync(AutomationRunDto run)
    {
        try
        {
            return await _automationRunAppService.ReportRunForClientAsync(run);
        }
        catch
        {
            // ignore
            return null;
        }
    }

    private async Task HeartbeatRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(NodeConsts.OfflineThresholdSeconds / 3));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    await _automationRunAppService.HeartbeatRunForClientAsync(runId);
                }
                catch
                {
                    // ignore
                }
            }
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
    }

    private async Task HandleRunReportAsync(AutomationExecutionContext context, AutomationRunReportResultDto? report)
    {
        if (report is not { AutomationPaused: true })
        {
            return;
        }

        await CreateAgentLogAsync(
            L("AgentLog.AutomationPausedAfterFailures"),
            p => p.AddProperty("AutomationName", context.Automation.Name)
                .AddProperty("ConsecutiveFailures", report.ConsecutiveFailures)
        );

        _escalationService.Notify(
            context.Automation,
            $"The automation was paused after {report.ConsecutiveFailures} consecutive failed runs."
        );
    }

    private async Task ReportCurrentActivityAsync()
    {
        var automationName = _currentAutomationName;
        var isExecutingAutomation = automationName != null;
        var isListening = _realTimeListeners.EventTriggeredAutomations.Count > 0;

        await _realTimeListeners.ReportActivityAsync(
            new AgentActivityDto
            {
                AgentId = _agentId,
                State = isExecutingAutomation
                    ? AgentActivityState.ExecutingAutomation
                    : isListening ? AgentActivityState.Listening : AgentActivityState.Idle,
                Title = isExecutingAutomation ? automationName : isListening ? "Listening for events" : null,
                Detail = isExecutingAutomation ? _agent?.Automations.FirstOrDefault(x => x.Id == _currentAutomationId)?.Steps.Count is int stepCount ? $"Automation with {stepCount} step(s)" : null : null,
                AutomationId = _currentAutomationId == Guid.Empty ? null : _currentAutomationId,
                SinceUtc = DateTime.UtcNow,
                LastSeenUtc = DateTime.UtcNow
            });
    }

    internal async Task UpdateAutomationStatusAsync(Guid automationId, AutomationStatus status)
    {
        await _agentAutomationAppService.UpdateAutomationForClientAsync(
            new AutomationUpdateForClientDto
            {
                Id = automationId,
                Status = status
            }
        );
    }

    internal async Task CreateAgentLogAsync(string message, Action<ExtraPropertyDictionary>? configureProperties = null)
    {
        var log = new AgentLogUpsertDto
        {
            AgentId = _agent.Id,
            Message = message
        };

        configureProperties?.Invoke(log.ExtraProperties);

        await _agentLogAppService.CreateAgentLogForClientAsync(log);
    }

    private static string L(string name)
    {
        return new FixedLocalizableString(name).Value;
    }

    private class QueuedAutomation
    {
        public required AutomationExecutionContext Context { get; set; }

        public required TaskCompletionSource<AutomationExecutionResult> CompletionSource { get; set; }

        public CancellationToken CancellationToken { get; set; }
    }
}