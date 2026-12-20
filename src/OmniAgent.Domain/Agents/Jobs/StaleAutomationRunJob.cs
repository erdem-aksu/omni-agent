using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using OmniAgent.Data;
using OmniAgent.Localization;
using OmniAgent.Nodes;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class StaleAutomationRunJob : IStaleAutomationRunJob, ITransientDependency
{
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;
    private readonly IClock _clock;
    private readonly ILogger<StaleAutomationRunJob> _logger;

    public StaleAutomationRunJob(
        IRepository<AutomationRun, Guid> automationRunRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<Node, Guid> nodeRepository,
        IUnitOfWorkManager unitOfWorkManager,
        IStringLocalizer<OmniAgentResource> localizer,
        IClock clock,
        ILogger<StaleAutomationRunJob> logger)
    {
        _automationRunRepository = automationRunRepository;
        _agentRepository = agentRepository;
        _nodeRepository = nodeRepository;
        _unitOfWorkManager = unitOfWorkManager;
        _localizer = localizer;
        _clock = clock;
        _logger = logger;
    }

    public async Task ExecuteAsync()
    {
        var now = _clock.Now;
        var staleBefore = now.AddSeconds(-NodeConsts.OfflineThresholdSeconds);

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var staleRuns = await _automationRunRepository.AsyncExecuter.ToListAsync(
            (from run in await _automationRunRepository.GetQueryableAsync()
             join agent in await _agentRepository.GetQueryableAsync() on run.AgentId equals agent.Id
             join node in await _nodeRepository.GetQueryableAsync() on agent.NodeId equals node.Id
             where run.Status == AutomationRunStatus.Running
                   && run.StartTime < staleBefore
                   && (node.IsDisabled
                       || node.OfflineSinceUtc != null
                       || node.LastHeartbeatAtUtc == null
                       || node.LastHeartbeatAtUtc < staleBefore)
             select new { run.Id, run.StartTime }).Take(StaleAutomationRunJobConsts.BatchSize)
        );

        if (staleRuns.Count == 0)
        {
            return;
        }

        var message = _localizer["RunInterruptedNodeOffline"].Value;

        var failedRunIds = new List<Guid>();

        foreach (var staleRun in staleRuns)
        {
            var duration = now - staleRun.StartTime;

            var updated = await (await _automationRunRepository.GetQueryableAsync())
                .Where(x => x.Id == staleRun.Id && x.Status == AutomationRunStatus.Running)
                .ExecuteUpdateAsync(b => b
                    .SetProperty(x => x.Status, AutomationRunStatus.Failed)
                    .SetProperty(x => x.EndTime, now)
                    .SetProperty(x => x.Duration, duration)
                    .SetProperty(x => x.ErrorMessage, message));

            if (updated > 0)
            {
                failedRunIds.Add(staleRun.Id);
            }
        }

        var runningSteps = await _automationRunRepository.AsyncExecuter.ToListAsync(
            (await _automationRunRepository.GetQueryableAsync())
                .Where(x => failedRunIds.Contains(x.Id))
                .SelectMany(x => x.Steps)
                .Where(x => x.Status == AutomationStepStatus.InProgress)
                .Select(x => new { x.Id, x.StartTime })
        );

        await (await _automationRunRepository.GetQueryableAsync())
            .Where(x => failedRunIds.Contains(x.Id))
            .SelectMany(x => x.Steps)
            .Where(x => x.Status == AutomationStepStatus.InProgress)
            .ExecuteUpdateAsync(b => b
                .SetProperty(x => x.Status, AutomationStepStatus.Failed)
                .SetProperty(x => x.EndTime, now)
                .SetProperty(x => x.ErrorMessage, message));

        foreach (var step in runningSteps)
        {
            if (step.StartTime is not { } startTime)
            {
                continue;
            }

            var stepDuration = now - startTime;

            await (await _automationRunRepository.GetQueryableAsync())
                .Where(x => failedRunIds.Contains(x.Id))
                .SelectMany(x => x.Steps)
                .Where(x => x.Id == step.Id && x.Status == AutomationStepStatus.Failed && x.Duration == null)
                .ExecuteUpdateAsync(b => b.SetProperty(x => x.Duration, stepDuration));
        }

        await unitOfWork.CompleteAsync();

        _logger.LogWarning(
            "Closed {RunCount} automation run(s) left running by their offline nodes",
            failedRunIds.Count
        );
    }
}