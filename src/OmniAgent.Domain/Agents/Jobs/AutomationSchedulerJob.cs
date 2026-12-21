using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cronos;
using Microsoft.Extensions.Logging;
using OmniAgent.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AutomationSchedulerJob : IAutomationSchedulerJob, ITransientDependency
{
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AutomationRun, Guid> _automationRunRepository;
    private readonly IAutomationTargetAccessChecker _targetAccessChecker;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;
    private readonly ILogger<AutomationSchedulerJob> _logger;

    public AutomationSchedulerJob(
        IRepository<Automation, Guid> automationRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<AutomationRun, Guid> automationRunRepository,
        IAutomationTargetAccessChecker targetAccessChecker,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock,
        ILogger<AutomationSchedulerJob> logger)
    {
        _automationRepository = automationRepository;
        _agentRepository = agentRepository;
        _automationRunRepository = automationRunRepository;
        _targetAccessChecker = targetAccessChecker;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
        _logger = logger;
    }

    public async Task ExecuteAsync()
    {
        var now = _clock.Now;

        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        await BackfillNextExecutionAsync(now);
        var createdRunCount = await EnqueueDueAutomationsAsync(now);

        await unitOfWork.CompleteAsync();

        if (createdRunCount > 0)
        {
            _logger.LogInformation("Queued {RunCount} automation run(s) for due automations", createdRunCount);
        }
    }

    private async Task BackfillNextExecutionAsync(DateTime now)
    {
        var unscheduled = await _automationRepository.AsyncExecuter.ToListAsync(
            (await _automationRepository.GetQueryableAsync())
            .Where(
                x => x.IsActive
                     && x.Type == AutomationType.Scheduled
                     && x.NextExecution == null
                     && (x.StartDate == null || x.StartDate <= now)
                     && (x.EndDate == null || x.EndDate > now)
            )
            .Take(AutomationRunLimits.SchedulerBatchSize)
        );

        foreach (var automation in unscheduled)
        {
            var next = CalculateNextExecution(automation, automation.LastExecution ?? automation.CreationTime);
            automation.NextExecution = next ?? now.AddYears(1);

            await _automationRepository.UpdateAsync(automation, autoSave: false);
        }
    }

    private async Task<int> EnqueueDueAutomationsAsync(DateTime now)
    {
        var due = await _automationRepository.AsyncExecuter.ToListAsync(
            (await _automationRepository.GetQueryableAsync())
            .Where(
                x => x.IsActive
                     && x.Type == AutomationType.Scheduled
                     && x.NextExecution != null
                     && x.NextExecution <= now
                     && (x.StartDate == null || x.StartDate <= now)
                     && (x.EndDate == null || x.EndDate > now)
            )
            .OrderBy(x => x.NextExecution)
            .Take(AutomationRunLimits.SchedulerBatchSize)
        );

        if (due.Count == 0)
        {
            return 0;
        }

        var targetAgentIds = due.SelectMany(x => x.GetTargetAgentIds()).Distinct().ToList();
        var agents = targetAgentIds.Count == 0
            ? new Dictionary<Guid, Agent>()
            : (await _agentRepository.GetListAsync(x => targetAgentIds.Contains(x.Id))).ToDictionary(x => x.Id);

        var createdRunCount = 0;

        foreach (var automation in due)
        {
            var observedNext = automation.NextExecution;
            var next = CalculateNextExecution(automation, now);

            var claimed = await (await _automationRepository.GetQueryableAsync())
                .Where(x => x.Id == automation.Id && x.NextExecution == observedNext)
                .ExecuteUpdateAsync(
                    setters =>
                    {
                        setters.SetProperty(x => x.LastExecution, now);

                        if (next == null)
                        {
                            setters
                                .SetProperty(x => x.NextExecution, (DateTime?) null)
                                .SetProperty(x => x.IsActive, false);
                        }
                        else
                        {
                            setters.SetProperty(x => x.NextExecution, next.Value);
                        }
                    }
                );

            if (claimed == 0 || observedNext == null || next == null)
            {
                continue;
            }

            var run = await CreateRunAsync(automation, agents, now);

            if (run == null)
            {
                continue;
            }

            await _automationRunRepository.InsertAsync(run, autoSave: false);
            createdRunCount++;
        }

        return createdRunCount;
    }

    // A missed schedule is compensated once and the cadence then resumes from now.
    private static DateTime? CalculateNextExecution(Automation automation, DateTime from) =>
        automation.Interval != null
            ? from.Add(automation.Interval.ToTimeSpan())
            : !string.IsNullOrEmpty(automation.Cron)
                ? CronExpression.Parse(automation.Cron).GetNextOccurrence(from, TimeZoneInfo.Utc)
                : null;

    private async Task<AutomationRun?> CreateRunAsync(Automation automation, Dictionary<Guid, Agent> agents, DateTime now)
    {
        var steps = automation.Steps.OrderBy(x => x.Order).Take(AgentRunLimits.MaxSteps).ToList();
        var targets = ResolveStepTargets(steps);

        if (targets.Any(x => x.Value == null))
        {
            _logger.LogWarning(
                "Automation {AutomationId} was not queued because it has no target agent for every step",
                automation.Id
            );

            return null;
        }

        var targetIds = targets.Values.OfType<Guid>().Distinct().ToList();

        if (targetIds.Any(x => !agents.ContainsKey(x)))
        {
            _logger.LogWarning("Automation {AutomationId} targets an agent that no longer exists", automation.Id);

            return null;
        }

        try
        {
            await _targetAccessChecker.CheckAsync(automation.UserId, targetIds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Automation {AutomationId} was not queued because its owner cannot run a target agent",
                automation.Id
            );

            return null;
        }

        var timeoutSeconds = automation.Timeout.HasValue
            ? Math.Clamp((int) automation.Timeout.Value.TotalSeconds, 1, AgentRunLimits.MaxStepTimeoutSeconds)
            : AutomationRunLimits.DefaultTimeoutSeconds;

        var run = new AutomationRun(Guid.NewGuid())
        {
            AutomationId = automation.Id,
            OwnerUserId = automation.UserId,
            AutomationName = automation.Name,
            TriggerType = automation.Type,
            Status = steps.Count == 0 ? AutomationRunStatus.Completed : AutomationRunStatus.Pending,
            StartTime = now,
            EndTime = steps.Count == 0 ? now : null,
            Duration = steps.Count == 0 ? TimeSpan.Zero : null,
            DeadlineUtc = now.AddSeconds(timeoutSeconds),
            MaxTokens = automation.MaxTokens,
            MaxToolCalls = automation.MaxToolCalls,
            MaxModelRequestsPerStep = automation.MaxModelRequestsPerStep,
            IsDryRun = automation.DryRun
        };

        var isFirstStep = true;

        foreach (var step in steps)
        {
            var targetAgentId = targets[step.Order]!.Value;

            run.Steps.Add(
                new AutomationStepRun(Guid.NewGuid())
                {
                    AutomationRunId = run.Id,
                    Order = step.Order,
                    Name = step.Name,
                    TargetAgentId = targetAgentId,
                    TargetAgentName = agents[targetAgentId].Name,
                    AgentRunId = Guid.NewGuid(),
                    Status = AutomationStepStatus.Pending,
                    Step = step,
                    NextAttemptTime = isFirstStep ? now : DateTime.MaxValue,
                    TimeoutSeconds = step.TimeoutSeconds
                }
            );

            isFirstStep = false;
        }

        return run;
    }

    // Control steps carry no target of their own, so they run on the nearest agent step of the run.
    private static Dictionary<int, Guid?> ResolveStepTargets(List<AutomationStep> steps)
    {
        var targets = new Dictionary<int, Guid?>();
        Guid? previous = null;

        foreach (var step in steps)
        {
            if (step.TargetAgentId.HasValue)
            {
                previous = step.TargetAgentId;
            }

            targets[step.Order] = previous;
        }

        Guid? next = null;

        foreach (var step in steps.AsEnumerable().Reverse())
        {
            if (targets[step.Order] == null)
            {
                targets[step.Order] = next;
            }

            next = targets[step.Order] ?? next;
        }

        return targets;
    }
}