using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AutomationRunCanceller : IAutomationRunCanceller, ITransientDependency
{
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<AutomationStepRun, Guid> _automationStepRunRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IAutomationStepDispatcher _dispatcher;
    private readonly IAsyncQueryableExecuter _asyncExecuter;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly IClock _clock;
    private readonly IDistributedEventBus _eventBus;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AutomationRunCanceller(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<AutomationStepRun, Guid> automationStepRunRepository,
        IRepository<Automation, Guid> automationRepository,
        IAutomationStepDispatcher dispatcher,
        IAsyncQueryableExecuter asyncExecuter,
        IUnitOfWorkManager unitOfWorkManager,
        IAbpDistributedLock distributedLock,
        IClock clock,
        IDistributedEventBus eventBus,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _automationRunRepository = automationRunRepository;
        _automationStepRunRepository = automationStepRunRepository;
        _automationRepository = automationRepository;
        _dispatcher = dispatcher;
        _asyncExecuter = asyncExecuter;
        _unitOfWorkManager = unitOfWorkManager;
        _distributedLock = distributedLock;
        _clock = clock;
        _eventBus = eventBus;
        _localizer = localizer;
    }

    public async Task CancelByAgentRunAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        var automationRunId = await _asyncExecuter.FirstOrDefaultAsync(
            (await _automationStepRunRepository.GetQueryableAsync())
            .Where(x => x.AgentRunId == agentRunId)
            .Select(x => x.AutomationRunId),
            cancellationToken
        );

        if (automationRunId != Guid.Empty)
        {
            await CancelRunAsync(automationRunId, cancellationToken);
        }
    }

    public async Task CancelChatSessionRunsAsync(
        Guid chatSessionId,
        Guid agentId,
        CancellationToken cancellationToken = default)
    {
        List<Guid> runIds;

        using (var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true))
        {
            // Newest first, so cancelling the running one does not let a queued one start.
            runIds = await _asyncExecuter.ToListAsync(
                (await _automationRunRepository.GetQueryableAsync())
                .Where(
                    x => x.ChatSessionId == chatSessionId
                         && x.Steps.Any(s => s.TargetAgentId == agentId)
                         && (x.Status == AutomationRunStatus.Pending
                             || x.Status == AutomationRunStatus.Running
                             || x.Status == AutomationRunStatus.Waiting)
                )
                .OrderByDescending(x => x.StartTime)
                .Select(x => x.Id),
                cancellationToken
            );

            await unitOfWork.CompleteAsync();
        }

        foreach (var runId in runIds)
        {
            await CancelRunAsync(runId, cancellationToken);
        }
    }

    public async Task CancelAgentChatRunsAsync(Guid agentId, CancellationToken cancellationToken = default)
    {
        List<Guid> chatSessionIds;

        using (var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true))
        {
            chatSessionIds = await _asyncExecuter.ToListAsync(
                (await _automationRunRepository.GetQueryableAsync())
                .Where(
                    x => x.ChatSessionId != null
                         && x.Steps.Any(s => s.TargetAgentId == agentId)
                         && (x.Status == AutomationRunStatus.Pending
                             || x.Status == AutomationRunStatus.Running
                             || x.Status == AutomationRunStatus.Waiting)
                )
                .Select(x => x.ChatSessionId!.Value)
                .Distinct(),
                cancellationToken
            );

            await unitOfWork.CompleteAsync();
        }

        foreach (var chatSessionId in chatSessionIds)
        {
            await CancelChatSessionRunsAsync(chatSessionId, agentId, cancellationToken);
        }

        foreach (var chatSessionId in chatSessionIds)
        {
            await _eventBus.PublishAsync(
                new AgentChatEventEto
                {
                    Type = AgentChatEventType.ChatResponse,
                    AgentId = agentId,
                    SessionId = chatSessionId.ToString(),
                    Content = _localizer["ChatRunAgentNotReconnected"]
                },
                onUnitOfWorkComplete: false
            );
        }
    }

    public async Task CancelRunAsync(Guid automationRunId, CancellationToken cancellationToken = default)
    {
        await using var stateLock = await _distributedLock.AcquireRunStateAsync(cancellationToken);
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var now = _clock.Now;
        var queue = new Queue<Guid>();
        var agentRunIds = new Dictionary<Guid, List<Guid>>();
        var automationIds = new HashSet<Guid>();
        queue.Enqueue(automationRunId);

        while (queue.Count > 0)
        {
            var runId = queue.Dequeue();
            var run = await _asyncExecuter.FirstOrDefaultAsync(
                (await _automationRunRepository.WithDetailsAsync(x => x.Steps)).Where(x => x.Id == runId),
                cancellationToken
            );

            if (run == null || run.IsTerminal())
            {
                continue;
            }

            foreach (var step in run.Steps.Where(
                         x => x.TargetAgentId.HasValue
                              && x.Status is AutomationStepStatus.Dispatched or AutomationStepStatus.Running
                     ))
            {
                var targetAgentId = step.TargetAgentId!.Value;

                if (!agentRunIds.TryGetValue(targetAgentId, out var ids))
                {
                    ids = [];
                    agentRunIds[targetAgentId] = ids;
                }

                ids.Add(step.AgentRunId);
            }

            run.Status = AutomationRunStatus.Cancelled;
            run.EndTime = now;
            run.Duration = now - run.StartTime;

            foreach (var step in run.Steps.Where(
                         x => x.Status is AutomationStepStatus.Pending or AutomationStepStatus.Dispatched or AutomationStepStatus.Running
                     ))
            {
                step.Status = AutomationStepStatus.Cancelled;
                step.NextAttemptTime = null;
                step.EndTime = now;
            }

            await _automationRunRepository.UpdateAsync(run, autoSave: false);

            if (run.AutomationId is { } automationId)
            {
                automationIds.Add(automationId);
            }

            var childRunIds = await _asyncExecuter.ToListAsync(
                (await _automationRunRepository.GetQueryableAsync())
                .Where(
                    x => x.ParentRunId == runId
                         && (x.Status == AutomationRunStatus.Pending || x.Status == AutomationRunStatus.Running || x.Status == AutomationRunStatus.Waiting)
                )
                .Select(x => x.Id),
                cancellationToken
            );

            foreach (var childRunId in childRunIds)
            {
                queue.Enqueue(childRunId);
            }
        }

        if (automationIds.Count > 0)
        {
            foreach (var automation in await _automationRepository.GetListAsync(x => automationIds.Contains(x.Id)))
            {
                automation.ApplyRunStatus(AutomationRunStatus.Cancelled);

                await _automationRepository.UpdateAsync(automation, autoSave: false);
            }
        }

        await unitOfWork.CompleteAsync();

        foreach (var (targetAgentId, runIds) in agentRunIds)
        {
            try
            {
                await _dispatcher.CancelAsync(targetAgentId, runIds, cancellationToken);
            }
            catch (Exception)
            {
                // ignore
            }
        }
    }
}