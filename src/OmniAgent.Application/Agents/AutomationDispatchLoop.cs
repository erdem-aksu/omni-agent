using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Chats;
using OmniAgent.Data;
using OmniAgent.Emailing;
using OmniAgent.Localization;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Linq;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AutomationDispatchLoop : ITransientDependency
{
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<AutomationStepRun, Guid> _automationStepRunRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IRepository<AgentRun, Guid> _agentRunRepository;
    private readonly IAutomationStepDispatcher _dispatcher;
    private readonly IAutomationTargetAccessChecker _targetAccessChecker;
    private readonly ISettingProvider _settingProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IAsyncQueryableExecuter _asyncExecuter;
    private readonly IClock _clock;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly IDistributedEventBus _eventBus;
    private readonly IWorkflowEmailer _workflowEmailer;
    private readonly ILogger<AutomationDispatchLoop> _logger;

    public AutomationDispatchLoop(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<AutomationStepRun, Guid> automationStepRunRepository,
        IRepository<Automation, Guid> automationRepository,
        IRepository<AgentRun, Guid> agentRunRepository,
        IAutomationStepDispatcher dispatcher,
        IAutomationTargetAccessChecker targetAccessChecker,
        ISettingProvider settingProvider,
        IUnitOfWorkManager unitOfWorkManager,
        IAsyncQueryableExecuter asyncExecuter,
        IClock clock,
        IStringLocalizer<OmniAgentResource> localizer,
        IAbpDistributedLock distributedLock,
        IDistributedEventBus eventBus,
        IWorkflowEmailer workflowEmailer,
        ILogger<AutomationDispatchLoop> logger)
    {
        _automationRunRepository = automationRunRepository;
        _automationStepRunRepository = automationStepRunRepository;
        _automationRepository = automationRepository;
        _agentRunRepository = agentRunRepository;
        _dispatcher = dispatcher;
        _targetAccessChecker = targetAccessChecker;
        _settingProvider = settingProvider;
        _unitOfWorkManager = unitOfWorkManager;
        _asyncExecuter = asyncExecuter;
        _clock = clock;
        _localizer = localizer;
        _distributedLock = distributedLock;
        _eventBus = eventBus;
        _workflowEmailer = workflowEmailer;
        _logger = logger;
    }

    public virtual async Task<List<ClaimedStep>> ClaimAsync(CancellationToken cancellationToken = default)
    {
        await using var stateLock = await _distributedLock.AcquireRunStateAsync(cancellationToken);

        await CloseExpiredRunsAsync(cancellationToken);
        await RecoverExpiredDispatchesAsync(cancellationToken);

        return await ClaimReadyStepsAsync(cancellationToken);
    }

    public virtual async Task<int> DispatchAsync(IReadOnlyList<ClaimedStep> claimed, CancellationToken cancellationToken = default)
    {
        if (claimed.Count == 0)
        {
            return 0;
        }

        var inFlight = claimed
            .Select(step => (Step: step, Task: _dispatcher.DispatchAsync(step.Run.OwnerUserId, step.Dispatch, cancellationToken)))
            .ToList();

        while (inFlight.Count > 0)
        {
            var finished = await Task.WhenAny(inFlight.Select(x => x.Task));
            var item = inFlight.First(x => x.Task == finished);
            inFlight.Remove(item);

            AutomationStepDispatchResult result;

            try
            {
                result = await item.Task;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Dispatching automation step {StepRunId} failed", item.Step.Step.Id);
                result = AutomationStepDispatchResult.FromError(ex);
            }

            await ApplyDispatchResultWithRetryAsync(item.Step, result, cancellationToken);
        }

        return claimed.Count;
    }

    public async Task<int> DispatchOnceAsync(CancellationToken cancellationToken = default)
    {
        var claimed = await ClaimAsync(cancellationToken);

        return await DispatchAsync(claimed, cancellationToken);
    }

    private async Task CloseExpiredRunsAsync(CancellationToken cancellationToken)
    {
        var now = _clock.Now;

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var expired = await _asyncExecuter.ToListAsync(
            (await _automationRunRepository.GetQueryableAsync())
            .Where(
                x => (x.Status == AutomationRunStatus.Pending || x.Status == AutomationRunStatus.Running || x.Status == AutomationRunStatus.Waiting)
                     && x.DeadlineUtc < now
            )
            .Select(
                x => new
                {
                    x.Id,
                    x.StartTime,
                    x.AutomationId,
                    x.ChatSessionId,
                    TargetAgentId = x.Steps.Select(s => s.TargetAgentId).FirstOrDefault()
                }
            )
            .Take(AutomationRunLimits.DispatchBatchSize),
            cancellationToken
        );

        foreach (var run in expired)
        {
            var error = _localizer["AutomationRunTimedOut", now - run.StartTime].Value;

            await (await _automationRunRepository.GetQueryableAsync())
                .Where(
                    x => x.Id == run.Id
                         && (x.Status == AutomationRunStatus.Pending || x.Status == AutomationRunStatus.Running || x.Status == AutomationRunStatus.Waiting)
                )
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.Status, AutomationRunStatus.Failed)
                        .SetProperty(x => x.EndTime, now)
                        .SetProperty(x => x.ErrorMessage, error),
                    cancellationToken
                );

            await CancelStepsAsync(run.Id, error, now, cancellationToken);
        }

        var automationIds = expired.Select(x => x.AutomationId).OfType<Guid>().Distinct().ToList();
        List<PausedAutomation> paused = [];

        if (automationIds.Count > 0)
        {
            await (await _automationRepository.GetQueryableAsync())
                .Where(x => automationIds.Contains(x.Id) && x.Status == AutomationStatus.InProgress)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Status, AutomationStatus.Failed),
                    cancellationToken
                );

            paused = await PauseOnConsecutiveFailuresAsync(automationIds, cancellationToken);
        }

        await unitOfWork.CompleteAsync();
        await NotifyPausedAsync(paused);

        if (expired.Count > 0)
        {
            _logger.LogWarning("Closed {RunCount} automation run(s) past their deadline", expired.Count);
        }

        foreach (var run in expired)
        {
            await ReportFailedChatRunAsync(run.ChatSessionId, run.TargetAgentId);
        }
    }

    private async Task RecoverExpiredDispatchesAsync(CancellationToken cancellationToken)
    {
        var now = _clock.Now;

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var recovered = await (await _automationStepRunRepository.GetQueryableAsync())
            .Where(x => x.Status == AutomationStepStatus.Dispatched && x.NextAttemptTime != null && x.NextAttemptTime < now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, AutomationStepStatus.Pending)
                    .SetProperty(x => x.NextAttemptTime, now)
                    .SetProperty(x => x.StartTime, (DateTime?) null)
                    .SetProperty(x => x.EndTime, (DateTime?) null)
                    .SetProperty(x => x.Duration, (TimeSpan?) null)
                    .SetProperty(x => x.ErrorMessage, _localizer["AutomationStepLeaseExpired"].Value),
                cancellationToken
            );

        await unitOfWork.CompleteAsync();

        if (recovered > 0)
        {
            _logger.LogWarning("Requeued {StepCount} dispatched automation step(s) whose lease expired", recovered);
        }
    }

    private async Task<List<ClaimedStep>> ClaimReadyStepsAsync(CancellationToken cancellationToken)
    {
        var now = _clock.Now;

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var allRuns = await _automationRunRepository.GetQueryableAsync();

        // The replies of an agent in one chat session share a stream, so its chat runs wait for the earlier ones.
        var runIds = await _asyncExecuter.ToListAsync(
            (from step in await _automationStepRunRepository.GetQueryableAsync()
             join run in allRuns on step.AutomationRunId equals run.Id
             where step.Status == AutomationStepStatus.Pending
                   && step.NextAttemptTime <= now
                   && (run.Status == AutomationRunStatus.Pending || run.Status == AutomationRunStatus.Running || run.Status == AutomationRunStatus.Waiting)
                   && (run.OrderingKey == null
                       || !allRuns.Any(
                           x => x.OrderingKey == run.OrderingKey
                                && x.StartTime < run.StartTime
                                && (x.Status == AutomationRunStatus.Pending || x.Status == AutomationRunStatus.Running || x.Status == AutomationRunStatus.Waiting)
                                && x.Steps.Any(s => s.TargetAgentId == step.TargetAgentId)
                       ))
             // Chat steps are claimed first, so a backlog of automation steps cannot push them out of the batch.
             orderby run.CapacityPolicy == RunCapacityPolicy.Counted, step.NextAttemptTime, step.AutomationRunId
             select step.AutomationRunId)
            .Take(AutomationRunLimits.DispatchBatchSize)
            .NotCacheable(),
            cancellationToken
        );

        if (runIds.Count == 0)
        {
            await unitOfWork.CompleteAsync();

            return [];
        }

        var runs = await _asyncExecuter.ToListAsync(
            (await _automationRunRepository.WithDetailsAsync(x => x.Steps))
            .Where(x => runIds.Contains(x.Id))
            .OrderBy(x => x.Id),
            cancellationToken
        );

        var automationIds = runs.Select(x => x.AutomationId).OfType<Guid>().Distinct().ToList();
        var automations = (await _asyncExecuter.ToListAsync(
            (await _automationRepository.GetQueryableAsync()).Where(x => automationIds.Contains(x.Id)),
            cancellationToken
        )).ToDictionary(x => x.Id);

        var capacity = Math.Max(
            1,
            await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.MaxConcurrentAutomations)
        );

        var agentIds = runs.SelectMany(x => x.Steps)
            .Where(x => x.TargetAgentId.HasValue)
            .Select(x => x.TargetAgentId!.Value)
            .Distinct()
            .ToList();
        // Chat steps do not use up automation capacity.
        var runningCounts = (await _asyncExecuter.ToListAsync(
            (from step in await _automationStepRunRepository.GetQueryableAsync()
             join run in allRuns on step.AutomationRunId equals run.Id
             where run.CapacityPolicy == RunCapacityPolicy.Counted
                   && step.TargetAgentId.HasValue
                   && agentIds.Contains(step.TargetAgentId.Value)
                   && (step.Status == AutomationStepStatus.Dispatched || step.Status == AutomationStepStatus.Running)
             group step by step.TargetAgentId into g
             select new { AgentId = g.Key, Count = g.Count() }),
            cancellationToken
        )).Where(x => x.AgentId.HasValue).ToDictionary(x => x.AgentId!.Value, x => x.Count);

        var verifiedTargets = await VerifyTargetAccessAsync(runs, now);
        var claimed = new List<ClaimedStep>();
        var runIdsToMarkRunning = new HashSet<Guid>();

        foreach (var run in runs)
        {
            var readySteps = run.Steps
                .Where(x => x.Status == AutomationStepStatus.Pending && x.NextAttemptTime <= now)
                .OrderBy(x => x.Order)
                .ToList();

            if (readySteps.Count == 0)
            {
                continue;
            }

            Automation? automation = null;

            if (run.AutomationId is { } runAutomationId && !automations.TryGetValue(runAutomationId, out automation))
            {
                FailStepForAccess(run, readySteps[0], _localizer["AutomationNotFound", runAutomationId].Value, now);
                continue;
            }

            // The compensation undoes a failed step, so it still runs when that step spent the budget.
            if (!readySteps.Any(x => x.IsCompensation) && GetBudgetExceededReason(run) is { } budgetError)
            {
                FailRun(run, budgetError, now);
                continue;
            }

            // Parallel automations dispatch every step whose dependencies are already satisfied; the
            // sequential mode keeps one step in flight per run so order and error policy stay exact.
            var isParallel = automation?.StepMode == StepExecutionMode.Parallel;
            var stepsToClaim = isParallel ? readySteps : [readySteps[0]];

            // Parallel steps run at the same time, so they share what is left of the run budget
            // instead of each one being allowed to spend all of it.
            var budgetSlots = isParallel
                ? run.Steps.Count(x => x.Status is AutomationStepStatus.Dispatched or AutomationStepStatus.Running)
                  + stepsToClaim.Count
                : 0;
            var remainingTokens = run.MaxTokens is { } maxTokens ? maxTokens - (run.TokensUsed ?? 0) : (long?) null;
            var remainingToolCalls = run.MaxToolCalls is { } maxToolCalls ? maxToolCalls - run.ToolCallCount : (int?) null;

            foreach (var step in stepsToClaim)
            {
                if (step.TargetAgentId is not { } targetAgentId)
                {
                    FailStepForAccess(run, step, _localizer["AutomationStepHasNoTargetAgent"].Value, now);
                    break;
                }

                string? accessError = null;

                if (!verifiedTargets.Contains((run.OwnerUserId, targetAgentId)))
                {
                    try
                    {
                        await _targetAccessChecker.CheckAsync(run.OwnerUserId, [targetAgentId]);
                    }
                    catch (Exception ex)
                    {
                        accessError = ex.Message;
                    }
                }

                if (accessError != null)
                {
                    FailStepForAccess(run, step, accessError, now);
                    break;
                }

                if (run.CapacityPolicy == RunCapacityPolicy.Counted)
                {
                    var used = runningCounts.GetValueOrDefault(targetAgentId)
                               + claimed.Count(x => x.Run.CapacityPolicy == RunCapacityPolicy.Counted && x.Step.TargetAgentId == targetAgentId);

                    if (used >= capacity)
                    {
                        break;
                    }
                }

                var claimedCount = await (await _automationStepRunRepository.GetQueryableAsync())
                    .Where(x => x.Id == step.Id && x.Status == AutomationStepStatus.Pending)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(x => x.Status, AutomationStepStatus.Dispatched)
                            .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1)
                            .SetProperty(x => x.StartTime, now)
                            .SetProperty(x => x.NextAttemptTime, now.AddSeconds(ResolveLeaseSeconds(step, automation))),
                        cancellationToken
                    );

                if (claimedCount == 0)
                {
                    continue;
                }

                long? stepMaxTokens = null;
                int? stepMaxToolCalls = null;

                if (budgetSlots > 0 && !step.IsCompensation)
                {
                    if (remainingTokens is { } tokens)
                    {
                        stepMaxTokens = Math.Max(0, tokens / budgetSlots);
                        remainingTokens = tokens - stepMaxTokens;
                    }

                    if (remainingToolCalls is { } toolCalls)
                    {
                        stepMaxToolCalls = Math.Max(0, toolCalls / budgetSlots);
                        remainingToolCalls = toolCalls - stepMaxToolCalls;
                    }

                    budgetSlots--;
                }

                runIdsToMarkRunning.Add(run.Id);
                claimed.Add(new ClaimedStep(run, step, CreateDispatch(run, step, automation, now, stepMaxTokens, stepMaxToolCalls)));
            }
        }

        if (runIdsToMarkRunning.Count > 0)
        {
            var runningRunIds = runIdsToMarkRunning.ToList();

            await (await _automationRunRepository.GetQueryableAsync())
                .Where(
                    x => runningRunIds.Contains(x.Id)
                         && (x.Status == AutomationRunStatus.Pending || x.Status == AutomationRunStatus.Waiting)
                )
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Status, AutomationRunStatus.Running),
                    cancellationToken
                );

            var runningAutomationIds = runs
                .Where(x => runIdsToMarkRunning.Contains(x.Id))
                .Select(x => x.AutomationId)
                .OfType<Guid>()
                .Distinct()
                .ToList();

            await (await _automationRepository.GetQueryableAsync())
                .Where(x => runningAutomationIds.Contains(x.Id) && x.Status == AutomationStatus.Pending)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Status, AutomationStatus.InProgress),
                    cancellationToken
                );
        }

        var failedAutomationIds = runs
            .Where(x => x.Status == AutomationRunStatus.Failed)
            .Select(x => x.AutomationId)
            .OfType<Guid>()
            .Distinct()
            .ToList();

        List<PausedAutomation> paused = [];

        if (failedAutomationIds.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            paused = await PauseOnConsecutiveFailuresAsync(failedAutomationIds, cancellationToken);
        }

        await unitOfWork.CompleteAsync();
        await NotifyPausedAsync(paused);

        foreach (var run in runs.Where(x => x.Status == AutomationRunStatus.Failed))
        {
            await ReportFailedChatRunAsync(run.ChatSessionId, run.Steps[0].TargetAgentId);
        }

        return claimed;
    }

    // A denied batch is left unverified, so each of its steps is checked alone and keeps its own error.
    private async Task<HashSet<(Guid OwnerUserId, Guid AgentId)>> VerifyTargetAccessAsync(List<AutomationRun> runs, DateTime now)
    {
        var verified = new HashSet<(Guid OwnerUserId, Guid AgentId)>();

        foreach (var owner in runs.GroupBy(x => x.OwnerUserId))
        {
            var agentIds = owner
                .SelectMany(x => x.Steps)
                .Where(x => x.Status == AutomationStepStatus.Pending && x.NextAttemptTime <= now && x.TargetAgentId.HasValue)
                .Select(x => x.TargetAgentId!.Value)
                .Distinct()
                .ToList();

            if (agentIds.Count == 0)
            {
                continue;
            }

            try
            {
                await _targetAccessChecker.CheckAsync(owner.Key, agentIds);
            }
            catch (Exception)
            {
                continue;
            }

            foreach (var agentId in agentIds)
            {
                verified.Add((owner.Key, agentId));
            }
        }

        return verified;
    }

    // The agent reports a result only once, so a busy lock is waited out instead of dropping it.
    private async Task<IAbpDistributedLockHandle> AcquireLockForResultAsync(ClaimedStep claimed, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                return await _distributedLock.AcquireRunStateAsync();
            }
            catch (TimeoutException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "The result of automation step {StepRunId} is still waiting for the run state lock", claimed.Step.Id);
            }
        }
    }

    // Applying again is safe: a result that was already saved no longer matches a dispatched step.
    private async Task ApplyDispatchResultWithRetryAsync(
        ClaimedStep claimed,
        AutomationStepDispatchResult result,
        CancellationToken cancellationToken)
    {
        foreach (var delaySeconds in AutomationRunLimits.ResultRetryDelaysSeconds)
        {
            try
            {
                await ApplyDispatchResultAsync(claimed, result, cancellationToken);

                return;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Applying the result of automation step {StepRunId} failed; retrying in {DelaySeconds} seconds", claimed.Step.Id, delaySeconds);
            }

            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
        }

        await ApplyDispatchResultAsync(claimed, result, cancellationToken);
    }

    private async Task ApplyDispatchResultAsync(
        ClaimedStep claimed,
        AutomationStepDispatchResult result,
        CancellationToken cancellationToken)
    {
        await using var stateLock = await AcquireLockForResultAsync(claimed, cancellationToken);
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var run = await _asyncExecuter.FirstOrDefaultAsync(
            (await _automationRunRepository.WithDetailsAsync(x => x.Steps)).Where(x => x.Id == claimed.Run.Id)
        );

        var step = run?.Steps.FirstOrDefault(x => x.Id == claimed.Step.Id);

        // A requeued step may have been claimed again, so an older attempt's result no longer counts.
        if (run == null || step == null || step.Status != AutomationStepStatus.Dispatched || step.AttemptCount != claimed.Attempt)
        {
            await unitOfWork.CompleteAsync();

            return;
        }

        var now = _clock.Now;
        var automation = run.AutomationId is { } automationId ? await _automationRepository.FindAsync(automationId) : null;
        var stepMode = automation?.StepMode ?? StepExecutionMode.Sequential;

        switch (result.Status)
        {
            case AutomationStepDispatchStatus.TargetOffline:
                await HandleTargetOfflineAsync(run, step, now);
                break;
            case AutomationStepDispatchStatus.Busy:
                step.Status = AutomationStepStatus.Pending;
                step.StartTime = null;
                step.EndTime = null;
                step.Duration = null;
                step.NextAttemptTime = now.AddSeconds(AutomationRunLimits.BusyRetryDelaySeconds);
                run.Status = AutomationRunStatus.Waiting;
                break;
            case AutomationStepDispatchStatus.Cancelled:
                step.SideEffectCompleted = result.StepResult?.SideEffectCompleted == true;
                FinishStep(step, AutomationStepStatus.Cancelled, result.ErrorMessage, now);
                CancelRun(run, now);
                break;
            case AutomationStepDispatchStatus.Completed:
                FinishStep(step, result.StepResult?.Skipped == true ? AutomationStepStatus.Skipped : AutomationStepStatus.Completed, result.StepResult?.Result, now);
                await AccumulateBudgetAsync(run, step);

                if (step.IsCompensation)
                {
                    FailRun(run, run.ErrorMessage, now);
                }
                else if (GetBudgetExceededReason(run) is { } budgetError)
                {
                    FailRun(run, budgetError, now);
                }
                else if (step.Step.LoopEndOrder is { } loopEndOrder)
                {
                    ApplyLoopStart(run, step, loopEndOrder, now);
                }
                else if (AutomationLoopState.Parse(run.LoopState) is { } loop && loop.EndOrder == step.Order)
                {
                    ApplyLoopEnd(run, step, loop, result.StepResult?.LoopCompleted == true, now);
                }
                else
                {
                    AdvanceRun(run, now, stepMode);
                }

                break;
            default:
                step.SideEffectCompleted = result.StepResult?.SideEffectCompleted == true;
                FinishStep(step, AutomationStepStatus.Failed, result.ErrorMessage ?? result.StepResult?.ErrorMessage, now);
                await AccumulateBudgetAsync(run, step);

                if (step.Step.LoopEndOrder is { } failedLoopEnd)
                {
                    SkipLoopBody(run, step.Order, failedLoopEnd, now);
                    ApplyErrorPolicy(run, step, now, stepMode);
                }
                else if (AutomationLoopState.Parse(run.LoopState) is { } failedLoop
                         && failedLoop.EndOrder == step.Order
                         && step.Step.ErrorPolicy == AutomationStepErrorPolicy.Continue)
                {
                    // The loop end itself failed under Continue, so the loop keeps its iteration like the agent engine did.
                    ApplyLoopEnd(run, step, failedLoop, untilMet: false, now);
                }
                else
                {
                    ApplyErrorPolicy(run, step, now, stepMode);
                }

                break;
        }

        if (automation != null && run.IsTerminal())
        {
            automation.ApplyRunStatus(run.Status);

            await _automationRepository.UpdateAsync(automation, autoSave: false);
        }

        await _automationRunRepository.UpdateAsync(run, autoSave: false);

        List<PausedAutomation> paused = [];

        if (automation != null && run.Status == AutomationRunStatus.Failed)
        {
            await unitOfWork.SaveChangesAsync();
            paused = await PauseOnConsecutiveFailuresAsync([automation.Id]);
        }

        await unitOfWork.CompleteAsync();
        await NotifyPausedAsync(paused);

        if (run.Status == AutomationRunStatus.Failed)
        {
            await ReportFailedChatRunAsync(run.ChatSessionId, step.TargetAgentId);
        }
    }

    private async Task ReportFailedChatRunAsync(Guid? chatSessionId, Guid? agentId)
    {
        if (chatSessionId == null || agentId == null)
        {
            return;
        }

        try
        {
            await _eventBus.PublishAsync(
                new AgentChatEventEto
                {
                    Type = AgentChatEventType.ChatResponse,
                    AgentId = agentId.Value,
                    SessionId = chatSessionId.Value.ToString(),
                    Content = ChatMessageKeys.RunStartFailed
                },
                onUnitOfWorkComplete: false
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reporting a failed chat run to session {SessionId} failed", chatSessionId);
        }
    }

    private async Task NotifyPausedAsync(List<PausedAutomation> paused)
    {
        foreach (var automation in paused)
        {
            try
            {
                await _workflowEmailer.SendAutomationPausedAsync(automation.UserId, automation.Name, automation.FailureCount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notifying the owner of paused automation {AutomationId} failed", automation.Id);
            }
        }
    }

    private async Task<List<PausedAutomation>> PauseOnConsecutiveFailuresAsync(
        IReadOnlyCollection<Guid> automationIds,
        CancellationToken cancellationToken = default)
    {
        var paused = new List<PausedAutomation>();
        var automations = await _asyncExecuter.ToListAsync(
            (await _automationRepository.GetQueryableAsync())
            .Where(x => automationIds.Contains(x.Id) && x.IsActive)
            .Select(x => new { x.Id, x.UserId, x.Name, x.MaxConsecutiveFailures }),
            cancellationToken
        );

        foreach (var automation in automations)
        {
            var threshold = automation.MaxConsecutiveFailures
                            ?? await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.Automation.MaxConsecutiveFailures);

            if (threshold <= 0)
            {
                continue;
            }

            var recent = await _asyncExecuter.ToListAsync(
                (await _automationRunRepository.GetQueryableAsync())
                .Where(
                    x => x.AutomationId == automation.Id
                         && (x.Status == AutomationRunStatus.Completed || x.Status == AutomationRunStatus.Failed)
                )
                .OrderByDescending(x => x.StartTime)
                .Take(threshold)
                .Select(x => x.Status)
                .NotCacheable(),
                cancellationToken
            );

            if (recent.Count < threshold || recent.Contains(AutomationRunStatus.Completed))
            {
                continue;
            }

            await (await _automationRepository.GetQueryableAsync())
                .Where(x => x.Id == automation.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsActive, false), cancellationToken);

            _logger.LogWarning("Paused automation {AutomationId} after {FailureCount} failed runs in a row", automation.Id, threshold);
            paused.Add(new PausedAutomation(automation.Id, automation.UserId, automation.Name, threshold));
        }

        return paused;
    }

    private void FailStepForAccess(AutomationRun run, AutomationStepRun step, string error, DateTime now)
    {
        _logger.LogWarning("Automation step {StepRunId} was not dispatched: {Error}", step.Id, error);

        FinishStep(step, AutomationStepStatus.Failed, error, now);
        FailRun(run, error, now);
    }

    private async Task HandleTargetOfflineAsync(AutomationRun run, AutomationStepRun step, DateTime now)
    {
        if (now >= run.DeadlineUtc)
        {
            var error = _localizer["AutomationTargetAgentOffline", step.TargetAgentName ?? step.TargetAgentId?.ToString() ?? "-"].Value;

            FinishStep(step, AutomationStepStatus.Failed, error, now);
            FailRun(run, error, now);

            return;
        }

        step.Status = AutomationStepStatus.Pending;
        step.StartTime = null;
        step.EndTime = null;
        step.Duration = null;
        step.NextAttemptTime = now.AddSeconds(GetOfflineRetryDelaySeconds(step.AttemptCount));
        run.Status = AutomationRunStatus.Waiting;
    }

    private static int GetOfflineRetryDelaySeconds(int attemptCount)
    {
        var index = Math.Clamp(attemptCount - 1, 0, AutomationRunLimits.OfflineRetryDelaysSeconds.Length - 1);

        return AutomationRunLimits.OfflineRetryDelaysSeconds[index];
    }

    private void ApplyLoopStart(AutomationRun run, AutomationStepRun step, int loopEndOrder, DateTime now)
    {
        if (AutomationLoopState.Parse(run.LoopState) != null)
        {
            FailRun(run, _localizer["Validation:NestedLoopsNotSupported"], now);
            return;
        }

        if (step.Status == AutomationStepStatus.Skipped)
        {
            SkipLoopBody(run, step.Order, loopEndOrder, now);
            AdvanceRun(run, now);
            return;
        }

        run.LoopState = new AutomationLoopState
        {
            LoopStepOrder = step.Order,
            EndOrder = loopEndOrder,
            Index = 0,
            MaxIterations = Math.Clamp(step.Step.MaxIterations ?? 1, 1, AgentRunLimits.MaxLoopIterations),
            UntilCondition = step.Step.UntilCondition
        }.Serialize();

        AdvanceRun(run, now);
    }

    private static void SkipLoopBody(AutomationRun run, int loopStartOrder, int loopEndOrder, DateTime now)
    {
        foreach (var skipped in run.Steps.Where(
                     x => x.Order > loopStartOrder
                          && x.Order <= loopEndOrder
                          && x.Status is AutomationStepStatus.Pending or AutomationStepStatus.Dispatched or AutomationStepStatus.Running
                 ))
        {
            skipped.Status = AutomationStepStatus.Skipped;
            skipped.NextAttemptTime = null;
            skipped.EndTime = now;
        }
    }

    private void ApplyLoopEnd(AutomationRun run, AutomationStepRun step, AutomationLoopState loop, bool untilMet, DateTime now)
    {
        loop.Iterations.Add(CreateIteration(loop, run));

        var finished = untilMet || loop.Index + 1 >= loop.MaxIterations;

        if (finished)
        {
            if (run.Steps.FirstOrDefault(x => x.Order == loop.LoopStepOrder) is { } loopStart)
            {
                loopStart.Result = $"The loop ran {loop.Iterations.Count} iteration(s).";
            }

            run.LoopState = null;
            AdvanceRun(run, now);
            return;
        }

        loop.Index++;
        run.LoopState = loop.Serialize();

        foreach (var bodyStep in run.Steps.Where(x => x.Order > loop.LoopStepOrder && x.Order <= loop.EndOrder))
        {
            ResetStep(bodyStep);
        }

        AdvanceRun(run, now);
    }

    private static AutomationLoopIterationState CreateIteration(AutomationLoopState loop, AutomationRun run) =>
        new()
        {
            Index = loop.Index,
            StepResults = run.Steps
                .Where(
                    x => x.Order > loop.LoopStepOrder
                         && x.Order <= loop.EndOrder
                         && x.Status is not (AutomationStepStatus.Pending or AutomationStepStatus.Dispatched or AutomationStepStatus.Running)
                )
                .ToDictionary(
                    x => x.Order,
                    x => new AutomationLoopStepResultState
                    {
                        Success = x.Status == AutomationStepStatus.Completed,
                        Skipped = x.Status == AutomationStepStatus.Skipped,
                        Result = x.Result.Truncate(AgentRunLimits.MaxOutputSummaryLength),
                        ErrorMessage = x.ErrorMessage.Truncate(AutomationRunLimits.MaxErrorLength),
                        Duration = x.Duration ?? TimeSpan.Zero
                    }
                )
        };

    private static void ResetStep(AutomationStepRun step)
    {
        step.AgentRunId = Guid.NewGuid();
        step.Status = AutomationStepStatus.Pending;
        step.Result = null;
        step.ErrorMessage = null;
        step.StartTime = null;
        step.EndTime = null;
        step.Duration = null;
        step.NextAttemptTime = DateTime.MaxValue;
        step.IsCompensation = false;
    }

    private void ApplyErrorPolicy(AutomationRun run, AutomationStepRun step, DateTime now, StepExecutionMode stepMode)
    {
        switch (step.Step.ErrorPolicy)
        {
            case AutomationStepErrorPolicy.Continue:
                AdvanceRun(run, now, stepMode);
                break;
            case AutomationStepErrorPolicy.Compensate
                when run.Steps.FirstOrDefault(
                         x => x.Order == step.Step.CompensateStepOrder && x.Order != step.Order && x.Status == AutomationStepStatus.Pending
                     ) is { } compensation:
                compensation.IsCompensation = true;
                compensation.NextAttemptTime = now;
                run.ErrorMessage = step.ErrorMessage;
                run.Status = AutomationRunStatus.Running;
                break;
            default:
                FailRun(run, step.ErrorMessage, now);
                break;
        }
    }

    private void AdvanceRun(AutomationRun run, DateTime now, StepExecutionMode stepMode = StepExecutionMode.Sequential)
    {
        if (stepMode == StepExecutionMode.Parallel)
        {
            AdvanceParallelRun(run, now);
            return;
        }

        var next = run.Steps
            .Where(x => x.Status == AutomationStepStatus.Pending && !x.IsCompensation)
            .OrderBy(x => x.Order)
            .FirstOrDefault();

        if (next == null)
        {
            var failed = run.Steps.LastOrDefault(x => x.Status == AutomationStepStatus.Failed);

            if (failed != null)
            {
                FailRun(run, failed.ErrorMessage, now);
            }
            else
            {
                run.Status = AutomationRunStatus.Completed;
                CloseRun(run, now);
            }

            return;
        }

        next.NextAttemptTime = now;
        run.Status = AutomationRunStatus.Running;
    }

    private void AdvanceParallelRun(AutomationRun run, DateTime now)
    {
        foreach (var step in run.Steps.Where(x => x.Status == AutomationStepStatus.Pending && !x.IsCompensation).OrderBy(x => x.Order))
        {
            if (step.Step.Dependencies.Count == 0)
            {
                step.NextAttemptTime = now;
                continue;
            }

            var dependencies = step.Step.Dependencies
                .Select(order => run.Steps.FirstOrDefault(x => x.Order == order))
                .ToList();

            if (dependencies.Any(x => x == null || x.Status is AutomationStepStatus.Skipped or AutomationStepStatus.Failed or AutomationStepStatus.Cancelled))
            {
                step.Status = AutomationStepStatus.Skipped;
                step.NextAttemptTime = null;
                step.EndTime = now;
                step.ErrorMessage = _localizer["AutomationStepDependenciesNotSatisfied"];
                continue;
            }

            if (dependencies.All(x => x!.Status == AutomationStepStatus.Completed))
            {
                step.NextAttemptTime = now;
            }
        }

        if (run.Steps.Any(x => x.Status == AutomationStepStatus.Pending))
        {
            run.Status = AutomationRunStatus.Running;
            return;
        }

        var failed = run.Steps.LastOrDefault(x => x.Status == AutomationStepStatus.Failed);

        if (failed != null)
        {
            FailRun(run, failed.ErrorMessage, now);
        }
        else
        {
            run.Status = AutomationRunStatus.Completed;
            CloseRun(run, now);
        }
    }

    private void FailRun(AutomationRun run, string? error, DateTime now)
    {
        run.Status = AutomationRunStatus.Failed;
        run.ErrorMessage = error.Truncate(AutomationRunLimits.MaxErrorLength);
        CloseRun(run, now);
        CancelPendingSteps(run, now);
    }

    private void CancelRun(AutomationRun run, DateTime now)
    {
        run.Status = AutomationRunStatus.Cancelled;
        CloseRun(run, now);
        CancelPendingSteps(run, now);
    }

    private static void CancelPendingSteps(AutomationRun run, DateTime now)
    {
        foreach (var step in run.Steps.Where(
                     x => x.Status is AutomationStepStatus.Pending or AutomationStepStatus.Dispatched or AutomationStepStatus.Running
                 ))
        {
            step.Status = AutomationStepStatus.Cancelled;
            step.NextAttemptTime = null;
            step.EndTime = now;
        }
    }

    private static void CloseRun(AutomationRun run, DateTime now)
    {
        run.EndTime = now;
        run.Duration = now - run.StartTime;
    }

    private static void FinishStep(AutomationStepRun step, AutomationStepStatus status, string? message, DateTime now)
    {
        step.Status = status;
        step.EndTime = now;
        step.Duration = now - (step.StartTime ?? now);
        step.NextAttemptTime = null;

        if (status is AutomationStepStatus.Completed or AutomationStepStatus.Skipped)
        {
            step.Result = message.Truncate(AutomationRunLimits.MaxResultLength);
            step.ErrorMessage = null;
        }
        else
        {
            step.ErrorMessage = message.Truncate(AutomationRunLimits.MaxErrorLength);
        }
    }

    private string? GetBudgetExceededReason(AutomationRun run) =>
        run.MaxTokens is { } maxTokens && (run.TokensUsed ?? 0) > maxTokens
            ? _localizer["AutomationTokenLimitExceeded", maxTokens].Value
            : run.MaxToolCalls is { } maxToolCalls && run.ToolCallCount > maxToolCalls
                ? _localizer["AutomationToolCallLimitExceeded", maxToolCalls].Value
                : null;

    private async Task AccumulateBudgetAsync(AutomationRun run, AutomationStepRun step)
    {
        var agentRun = await _agentRunRepository.FindAsync(step.AgentRunId);

        if (agentRun == null)
        {
            return;
        }

        run.TokensUsed = (run.TokensUsed ?? 0) + (agentRun.TokensUsed ?? 0);
        run.ModelRequestCount += agentRun.ModelRequestCount;
        run.ToolCallCount += agentRun.ToolCallCount;
    }

    private async Task CancelStepsAsync(Guid runId, string error, DateTime now, CancellationToken cancellationToken)
    {
        await (await _automationStepRunRepository.GetQueryableAsync())
            .Where(
                x => x.AutomationRunId == runId
                     && (x.Status == AutomationStepStatus.Pending || x.Status == AutomationStepStatus.Dispatched || x.Status == AutomationStepStatus.Running)
            )
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, AutomationStepStatus.Cancelled)
                    .SetProperty(x => x.EndTime, now)
                    .SetProperty(x => x.ErrorMessage, error),
                cancellationToken
            );
    }

    // A dispatched step may retry and run goal rounds before it reports, so its lease covers every
    // attempt; the run deadline still closes the run when the whole budget is spent.
    private static int ResolveLeaseSeconds(AutomationStepRun step, Automation? automation) =>
        ResolveAttemptsSeconds(step, automation) + AutomationRunLimits.DispatchedLeaseGraceSeconds;

    private static int ResolveAttemptsSeconds(AutomationStepRun step, Automation? automation)
    {
        var stepTimeout = Math.Min(step.TimeoutSeconds ?? AgentRunLimits.MaxStepTimeoutSeconds, AgentRunLimits.MaxStepTimeoutSeconds);
        var goalRounds = string.IsNullOrWhiteSpace(step.Step.GoalCondition)
            ? 0
            : Math.Clamp(step.Step.MaxGoalRounds ?? 1, 1, AgentRunLimits.MaxStepIterations);
        var retries = Math.Max(automation?.MaxRetries ?? 0, 0);
        var attempts = 1L + retries + goalRounds;

        // The agent waits 2, 4, 8... seconds before each retry.
        var retryDelays = Math.Pow(2, retries + 1) - 2;

        return (int) Math.Min(stepTimeout * attempts + retryDelays, AgentRunLimits.MaxStepTimeoutSeconds * 10L);
    }

    private static AgentStepDispatchDto CreateDispatch(
        AutomationRun run,
        AutomationStepRun step,
        Automation? automation,
        DateTime now,
        long? maxTokens = null,
        int? maxToolCalls = null)
    {
        var remainingSeconds = (int) Math.Max(1, (run.DeadlineUtc - now).TotalSeconds);
        var loop = AutomationLoopState.Parse(run.LoopState);
        var isLoopStart = step.Step.LoopEndOrder.HasValue;

        var previousResults = run.Steps
            .Where(x => x.Status is AutomationStepStatus.Completed or AutomationStepStatus.Skipped)
            .OrderBy(x => x.Order)
            .Select(
                x => new AutomationStepResumeData
                {
                    Order = x.Order,
                    Success = x.Status == AutomationStepStatus.Completed,
                    Result = x.Result,
                    ErrorMessage = x.ErrorMessage,
                    Duration = x.Duration ?? TimeSpan.Zero,
                    RetryCount = x.AttemptCount
                }
            )
            .ToList();

        // Inside a loop, steps that have not run yet in this iteration still see the previous
        // iteration's values, exactly like the in-memory step results of the old agent engine.
        if (loop?.Iterations.LastOrDefault() is { } lastIteration)
        {
            foreach (var (order, iterationResult) in lastIteration.StepResults.OrderBy(x => x.Key))
            {
                if (previousResults.Any(x => x.Order == order))
                {
                    continue;
                }

                previousResults.Add(
                    new AutomationStepResumeData
                    {
                        Order = order,
                        Success = iterationResult.Success,
                        Result = iterationResult.Result,
                        ErrorMessage = iterationResult.ErrorMessage,
                        Duration = iterationResult.Duration
                    }
                );
            }
        }

        return new AgentStepDispatchDto
        {
            TargetAgentId = step.TargetAgentId!.Value,
            OwnerUserId = run.OwnerUserId,
            AutomationId = run.AutomationId,
            ChatSessionId = run.ChatSessionId,
            CapacityPolicy = run.CapacityPolicy,
            AutomationName = run.AutomationName,
            AutomationType = automation?.Type ?? run.TriggerType,
            RunId = step.AgentRunId,
            ParentRunId = run.Id,
            Step = MapStep(step.Step),
            Automation = MapAutomation(run, step, automation, maxTokens, maxToolCalls),
            TriggerEventName = run.TriggerEventName,
            TriggerEventData = run.TriggerEventData,
            TriggerParameters = run.TriggerParameters,
            LoopStepOrder = loop?.LoopStepOrder ?? (isLoopStart ? step.Order : null),
            LoopEndOrder = loop?.EndOrder ?? step.Step.LoopEndOrder,
            LoopIterationIndex = loop?.Index ?? (isLoopStart ? 0 : null),
            LoopMaxIterations = loop?.MaxIterations
                              ?? (isLoopStart ? Math.Clamp(step.Step.MaxIterations ?? 1, 1, AgentRunLimits.MaxLoopIterations) : null),
            LoopUntilCondition = loop?.UntilCondition ?? (isLoopStart ? step.Step.UntilCondition : null),
            LoopIterations = loop?.ToIterationData() ?? [],
            PreviousStepResults = previousResults,
            MaxModelRequestsPerStep = run.MaxModelRequestsPerStep,
            DryRun = run.IsDryRun,
            TimeoutSeconds = Math.Min(remainingSeconds, ResolveAttemptsSeconds(step, automation))
        };
    }

    // The agent enforces the limits per step, so it gets what is left of the run budget. A compensation
    // keeps the full limits because it still runs when the failed step spent the budget.
    private static AutomationDto MapAutomation(
        AutomationRun run,
        AutomationStepRun step,
        Automation? automation,
        long? maxTokens = null,
        int? maxToolCalls = null) =>
        new()
        {
            Id = automation?.Id ?? run.ChatSessionId ?? run.Id,
            Name = automation?.Name ?? run.AutomationName,
            Description = automation?.Description ?? string.Empty,
            UserId = automation?.UserId ?? run.OwnerUserId,
            Type = automation?.Type ?? run.TriggerType,
            Priority = automation?.Priority ?? AutomationPriority.Normal,
            Status = automation?.Status ?? AutomationStatus.Pending,
            StepMode = automation?.StepMode ?? StepExecutionMode.Sequential,
            ContinueOnStepFailure = automation?.ContinueOnStepFailure ?? false,
            MaxRetries = automation?.MaxRetries ?? 0,
            Timeout = automation?.Timeout,
            MaxTokens = step.IsCompensation ? run.MaxTokens : maxTokens ?? run.MaxTokens - (run.TokensUsed ?? 0),
            MaxToolCalls = step.IsCompensation ? run.MaxToolCalls : maxToolCalls ?? run.MaxToolCalls - run.ToolCallCount,
            MaxModelRequestsPerStep = run.MaxModelRequestsPerStep,
            MaxConsecutiveFailures = automation?.MaxConsecutiveFailures,
            IsActive = true,
            DryRun = run.IsDryRun,
            TriggerEventName = run.TriggerEventName,
            Steps = run.Steps.OrderBy(x => x.Order).Select(x => MapStep(x.Step)).ToList()
        };

    private static AutomationStepDto MapStep(AutomationStep step) =>
        new()
        {
            Order = step.Order,
            Name = step.Name,
            Description = step.Description,
            Action = step.Action,
            Parameters = step.Parameters
                .Select(x => new AutomationStepParameterDto { Name = x.Name, Value = x.Value, IsTemplate = x.IsTemplate })
                .ToList(),
            Dependencies = [.. step.Dependencies],
            ExecutionType = step.ExecutionType,
            ForEachItems = step.ForEachItems,
            MaxConcurrency = step.MaxConcurrency,
            Condition = step.Condition,
            IsConditionAIAssisted = step.IsConditionAIAssisted,
            TimeoutSeconds = step.TimeoutSeconds,
            ErrorPolicy = step.ErrorPolicy,
            CompensateStepOrder = step.CompensateStepOrder,
            LoopEndOrder = step.LoopEndOrder,
            MaxIterations = step.MaxIterations,
            UntilCondition = step.UntilCondition,
            WaitSeconds = step.WaitSeconds,
            WaitUntilCondition = step.WaitUntilCondition,
            WaitTimeoutSeconds = step.WaitTimeoutSeconds,
            GoalCondition = step.GoalCondition,
            MaxGoalRounds = step.MaxGoalRounds
        };

    private sealed record PausedAutomation(Guid Id, Guid UserId, string Name, int FailureCount);

    public sealed class ClaimedStep(AutomationRun run, AutomationStepRun step, AgentStepDispatchDto dispatch)
    {
        public AutomationRun Run { get; } = run;

        public AutomationStepRun Step { get; } = step;

        public AgentStepDispatchDto Dispatch { get; } = dispatch;

        public int Attempt { get; } = step.AttemptCount + 1;
    }
}