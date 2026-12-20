using System;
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

        var staleRunIds = await _automationRunRepository.AsyncExecuter.ToListAsync(
            (from run in await _automationRunRepository.GetQueryableAsync()
             join agent in await _agentRepository.GetQueryableAsync() on run.AgentId equals agent.Id
             join node in await _nodeRepository.GetQueryableAsync() on agent.NodeId equals node.Id
             where run.Status == AutomationRunStatus.Running
                   && run.StartTime < staleBefore
                   && (node.IsDisabled
                       || node.OfflineSinceUtc != null
                       || node.LastHeartbeatAtUtc == null
                       || node.LastHeartbeatAtUtc < staleBefore)
             select run.Id).Take(StaleAutomationRunJobConsts.BatchSize)
        );

        if (staleRunIds.Count == 0)
        {
            return;
        }

        var message = _localizer["RunInterruptedNodeOffline"].Value;

        var failedRunCount = await (await _automationRunRepository.GetQueryableAsync())
            .Where(x => staleRunIds.Contains(x.Id) && x.Status == AutomationRunStatus.Running)
            .ExecuteUpdateAsync(b => b
                .SetProperty(x => x.Status, AutomationRunStatus.Failed)
                .SetProperty(x => x.EndTime, now)
                .SetProperty(x => x.Duration, x => (TimeSpan?)(now - x.StartTime))
                .SetProperty(x => x.ErrorMessage, message));

        await (await _automationRunRepository.GetQueryableAsync())
            .Where(x => staleRunIds.Contains(x.Id) && x.Status == AutomationRunStatus.Failed && x.EndTime == now)
            .SelectMany(x => x.Steps)
            .Where(x => x.Status == AutomationStepStatus.InProgress)
            .ExecuteUpdateAsync(b => b
                .SetProperty(x => x.Status, AutomationStepStatus.Failed)
                .SetProperty(x => x.EndTime, now)
                .SetProperty(x => x.Duration, x => now - x.StartTime)
                .SetProperty(x => x.ErrorMessage, message));

        await unitOfWork.CompleteAsync();

        _logger.LogWarning(
            "Closed {RunCount} automation run(s) left running by their offline nodes",
            failedRunCount
        );
    }
}