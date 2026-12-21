using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Data;
using OmniAgent.Localization;
using OmniAgent.Settings;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AutomationDispatchLoop : ITransientDependency
{
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<AutomationStepRun, Guid> _automationStepRunRepository;
    private readonly IRepository<AgentRun, Guid> _agentRunRepository;
    private readonly IAutomationStepDispatcher _dispatcher;
    private readonly IAutomationTargetAccessChecker _targetAccessChecker;
    private readonly ISettingProvider _settingProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IAsyncQueryableExecuter _asyncExecuter;
    private readonly IClock _clock;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly ILogger<AutomationDispatchLoop> _logger;

    public AutomationDispatchLoop(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<AutomationStepRun, Guid> automationStepRunRepository,
        IRepository<AgentRun, Guid> agentRunRepository,
        IAutomationStepDispatcher dispatcher,
        IAutomationTargetAccessChecker targetAccessChecker,
        ISettingProvider settingProvider,
        IUnitOfWorkManager unitOfWorkManager,
        IAsyncQueryableExecuter asyncExecuter,
        IClock clock,
        IStringLocalizer<OmniAgentResource> localizer,
        ILogger<AutomationDispatchLoop> logger)
    {
        _automationRunRepository = automationRunRepository;
        _automationStepRunRepository = automationStepRunRepository;
        _agentRunRepository = agentRunRepository;
        _dispatcher = dispatcher;
        _targetAccessChecker = targetAccessChecker;
        _settingProvider = settingProvider;
        _unitOfWorkManager = unitOfWorkManager;
        _asyncExecuter = asyncExecuter;
        _clock = clock;
        _localizer = localizer;
        _logger = logger;
    }

    public async Task<int> DispatchOnceAsync(CancellationToken cancellationToken = default)
    {
        await CloseExpiredRunsAsync(cancellationToken);
        await RecoverExpiredDispatchesAsync(cancellationToken);

        var claimed = await ClaimReadyStepsAsync(cancellationToken);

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

            await ApplyDispatchResultAsync(item.Step, result);
        }

        return claimed.Count;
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
            .Select(x => new { x.Id, x.StartTime })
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

        await unitOfWork.CompleteAsync();

        if (expired.Count > 0)
        {
            _logger.LogWarning("Closed {RunCount} automation run(s) past their deadline", expired.Count);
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

        var runIds = await _asyncExecuter.ToListAsync(
            (from step in await _automationStepRunRepository.GetQueryableAsync()
             join run in await _automationRunRepository.GetQueryableAsync() on step.AutomationRunId equals run.Id
             where step.Status == AutomationStepStatus.Pending
                   && step.NextAttemptTime <= now
                   && (run.Status == AutomationRunStatus.Pending || run.Status == AutomationRunStatus.Running || run.Status == AutomationRunStatus.Waiting)
             orderby step.NextAttemptTime, step.AutomationRunId
             select step.AutomationRunId)
            .Take(AutomationRunLimits.DispatchBatchSize),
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

        var capacity = Math.Max(
            1,
            await _settingProvider.GetAsync<int>(OmniAgentSettings.Agent.MaxConcurrentAutomations)
        );

        var agentIds = runs.SelectMany(x => x.Steps)
            .Where(x => x.TargetAgentId.HasValue)
            .Select(x => x.TargetAgentId!.Value)
            .Distinct()
            .ToList();
        var runningCounts = (await _asyncExecuter.ToListAsync(
            (await _automationStepRunRepository.GetQueryableAsync())
            .Where(
                x => x.TargetAgentId.HasValue
                     && agentIds.Contains(x.TargetAgentId.Value)
                     && (x.Status == AutomationStepStatus.Dispatched || x.Status == AutomationStepStatus.Running)
            )
            .GroupBy(x => x.TargetAgentId)
            .Select(g => new { AgentId = g.Key, Count = g.Count() }),
            cancellationToken
        )).Where(x => x.AgentId.HasValue).ToDictionary(x => x.AgentId!.Value, x => x.Count);

        var claimed = new List<ClaimedStep>();
        var runIdsToMarkRunning = new HashSet<Guid>();

        foreach (var run in runs)
        {
            var step = run.Steps
                .Where(x => x.Status == AutomationStepStatus.Pending && x.NextAttemptTime <= now)
                .OrderBy(x => x.Order)
                .FirstOrDefault();

            if (step == null)
            {
                continue;
            }

            if (GetBudgetExceededReason(run) is { } budgetError)
            {
                FailRun(run, budgetError, now);
                continue;
            }

            if (step.TargetAgentId is not { } targetAgentId)
            {
                FailStepForAccess(run, step, _localizer["AutomationStepHasNoTargetAgent"].Value, now);
                continue;
            }

            string? accessError = null;

            try
            {
                await _targetAccessChecker.CheckAsync(run.OwnerUserId, [targetAgentId]);
            }
            catch (Exception ex)
            {
                accessError = ex.Message;
            }

            if (accessError != null)
            {
                FailStepForAccess(run, step, accessError, now);
                continue;
            }

            var used = runningCounts.GetValueOrDefault(targetAgentId)
                       + claimed.Count(x => x.Step.TargetAgentId == targetAgentId);

            if (used >= capacity)
            {
                continue;
            }

            var claimedCount = await (await _automationStepRunRepository.GetQueryableAsync())
                .Where(x => x.Id == step.Id && x.Status == AutomationStepStatus.Pending)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.Status, AutomationStepStatus.Dispatched)
                        .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1)
                        .SetProperty(x => x.StartTime, now)
                        .SetProperty(x => x.NextAttemptTime, now.AddSeconds(ResolveLeaseSeconds(step))),
                    cancellationToken
                );

            if (claimedCount == 0)
            {
                continue;
            }

            runIdsToMarkRunning.Add(run.Id);
            claimed.Add(new ClaimedStep(run, step, CreateDispatch(run, step, now)));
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
        }

        await unitOfWork.CompleteAsync();

        return claimed;
    }

    private async Task ApplyDispatchResultAsync(ClaimedStep claimed, AutomationStepDispatchResult result)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var run = await _asyncExecuter.FirstOrDefaultAsync(
            (await _automationRunRepository.WithDetailsAsync(x => x.Steps)).Where(x => x.Id == claimed.Run.Id)
        );

        var step = run?.Steps.FirstOrDefault(x => x.Id == claimed.Step.Id);

        if (run == null || step == null || step.Status != AutomationStepStatus.Dispatched)
        {
            await unitOfWork.CompleteAsync();

            return;
        }

        var now = _clock.Now;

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
                FinishStep(step, AutomationStepStatus.Cancelled, result.ErrorMessage, now);
                CancelRun(run, now);
                break;
            case AutomationStepDispatchStatus.Completed:
                FinishStep(step, result.StepResult?.Skipped == true ? AutomationStepStatus.Skipped : AutomationStepStatus.Completed, result.StepResult?.Result, now);
                await AccumulateBudgetAsync(run, step);

                if (GetBudgetExceededReason(run) is { } budgetError)
                {
                    FailRun(run, budgetError, now);
                }
                else if (step.IsCompensation)
                {
                    FailRun(run, run.ErrorMessage, now);
                }
                else
                {
                    AdvanceRun(run, now);
                }

                break;
            default:
                FinishStep(step, AutomationStepStatus.Failed, result.ErrorMessage ?? result.StepResult?.ErrorMessage, now);
                ApplyErrorPolicy(run, step, now);
                break;
        }

        await _automationRunRepository.UpdateAsync(run, autoSave: false);

        await unitOfWork.CompleteAsync();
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

    private void ApplyErrorPolicy(AutomationRun run, AutomationStepRun step, DateTime now)
    {
        switch (step.Step.ErrorPolicy)
        {
            case AutomationStepErrorPolicy.Continue:
                AdvanceRun(run, now);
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

    private void AdvanceRun(AutomationRun run, DateTime now)
    {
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

    private static string? GetBudgetExceededReason(AutomationRun run) =>
        run.MaxTokens is { } maxTokens && (run.TokensUsed ?? 0) > maxTokens
            ? $"The token limit of {maxTokens} was exceeded."
            : run.MaxToolCalls is { } maxToolCalls && run.ToolCallCount > maxToolCalls
                ? $"The tool call limit of {maxToolCalls} was exceeded."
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

    private static int ResolveLeaseSeconds(AutomationStepRun step) =>
        Math.Min(step.TimeoutSeconds ?? AgentRunLimits.MaxStepTimeoutSeconds, AgentRunLimits.MaxStepTimeoutSeconds)
        + AutomationRunLimits.DispatchedLeaseGraceSeconds;

    private static AgentStepDispatchDto CreateDispatch(AutomationRun run, AutomationStepRun step, DateTime now)
    {
        var remainingSeconds = (int) Math.Max(1, (run.DeadlineUtc - now).TotalSeconds);

        return new AgentStepDispatchDto
        {
            TargetAgentId = step.TargetAgentId!.Value,
            OwnerUserId = run.OwnerUserId,
            AutomationId = run.AutomationId,
            AutomationName = run.AutomationName,
            AutomationType = run.TriggerType,
            RunId = step.AgentRunId,
            ParentRunId = run.Id,
            Step = MapStep(step.Step),
            PreviousStepResults = run.Steps
                .Where(x => x.Status is AutomationStepStatus.Completed or AutomationStepStatus.Skipped)
                .OrderBy(x => x.Order)
                .Select(
                    x => new AutomationStepResumeData
                    {
                        Order = x.Order,
                        Success = true,
                        Result = x.Result,
                        Duration = x.Duration ?? TimeSpan.Zero
                    }
                )
                .ToList(),
            MaxModelRequestsPerStep = run.MaxModelRequestsPerStep,
            DryRun = run.IsDryRun,
            TimeoutSeconds = Math.Min(remainingSeconds, step.TimeoutSeconds ?? remainingSeconds)
        };
    }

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
            Condition = step.Condition,
            IsConditionAIAssisted = step.IsConditionAIAssisted,
            TimeoutSeconds = step.TimeoutSeconds,
            ErrorPolicy = step.ErrorPolicy,
            CompensateStepOrder = step.CompensateStepOrder
        };

    private sealed class ClaimedStep(AutomationRun run, AutomationStepRun step, AgentStepDispatchDto dispatch)
    {
        public AutomationRun Run { get; } = run;

        public AutomationStepRun Step { get; } = step;

        public AgentStepDispatchDto Dispatch { get; } = dispatch;
    }
}