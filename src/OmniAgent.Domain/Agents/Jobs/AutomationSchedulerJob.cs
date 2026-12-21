using System;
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
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;
    private readonly ILogger<AutomationSchedulerJob> _logger;

    public AutomationSchedulerJob(
        IRepository<Automation, Guid> automationRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<AutomationRun, Guid> automationRunRepository,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock,
        ILogger<AutomationSchedulerJob> logger)
    {
        _automationRepository = automationRepository;
        _agentRepository = agentRepository;
        _automationRunRepository = automationRunRepository;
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

        var agentIds = due.Select(x => x.AgentId).Distinct().ToList();
        var agents = (await _agentRepository.GetListAsync(x => agentIds.Contains(x.Id))).ToDictionary(x => x.Id);

        var createdRunCount = 0;

        foreach (var automation in due)
        {
            if (!agents.TryGetValue(automation.AgentId, out var agent))
            {
                continue;
            }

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

            var run = CreateRun(automation, agent, now);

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

    private AutomationRun CreateRun(Automation automation, Agent agent, DateTime now)
    {
        var timeoutSeconds = automation.Timeout.HasValue
            ? Math.Clamp((int) automation.Timeout.Value.TotalSeconds, 1, AgentRunLimits.MaxStepTimeoutSeconds)
            : AutomationRunLimits.DefaultTimeoutSeconds;

        var run = new AutomationRun(Guid.NewGuid())
        {
            AutomationId = automation.Id,
            AgentId = automation.AgentId,
            OwnerUserId = agent.UserId,
            AutomationName = automation.Name,
            TriggerType = automation.Type,
            Status = automation.Steps.Count == 0 ? AutomationRunStatus.Completed : AutomationRunStatus.Pending,
            StartTime = now,
            EndTime = automation.Steps.Count == 0 ? now : null,
            Duration = automation.Steps.Count == 0 ? TimeSpan.Zero : null,
            DeadlineUtc = now.AddSeconds(timeoutSeconds),
            MaxTokens = automation.MaxTokens,
            MaxToolCalls = automation.MaxToolCalls,
            MaxModelRequestsPerStep = automation.MaxModelRequestsPerStep,
            IsDryRun = automation.DryRun
        };

        var isFirstStep = true;

        foreach (var step in automation.Steps.OrderBy(x => x.Order).Take(AgentRunLimits.MaxSteps))
        {
            run.Steps.Add(
                new AutomationStepRun(Guid.NewGuid())
                {
                    AutomationRunId = run.Id,
                    Order = step.Order,
                    Name = step.Name,
                    TargetAgentId = automation.AgentId,
                    TargetAgentName = agent.Name,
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
}