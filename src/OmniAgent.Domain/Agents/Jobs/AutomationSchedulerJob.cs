using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cronos;
using Microsoft.Extensions.Logging;
using OmniAgent.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AutomationSchedulerJob : IAutomationSchedulerJob, ITransientDependency
{
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IAutomationRunStarter _runStarter;
    private readonly ISettingManager _settingManager;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;
    private readonly ILogger<AutomationSchedulerJob> _logger;
    private readonly Dictionary<Guid, TimeZoneInfo> _timeZones = [];

    public AutomationSchedulerJob(
        IRepository<Automation, Guid> automationRepository,
        IAutomationRunStarter runStarter,
        ISettingManager settingManager,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock,
        ILogger<AutomationSchedulerJob> logger)
    {
        _automationRepository = automationRepository;
        _runStarter = runStarter;
        _settingManager = settingManager;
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
            var next = await CalculateNextExecutionAsync(automation, automation.LastExecution ?? automation.CreationTime);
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

        var createdRunCount = 0;

        foreach (var automation in due)
        {
            var observedNext = automation.NextExecution;
            var next = await CalculateNextExecutionAsync(automation, now);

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

            var run = await _runStarter.StartAsync(
                new AutomationRunStartInput
                {
                    Automation = automation,
                    TriggerType = AutomationType.Scheduled,
                    CommitImmediately = false
                }
            );

            if (run != null)
            {
                createdRunCount++;
            }
        }

        return createdRunCount;
    }

    // A missed schedule is compensated once and the cadence then resumes from now.
    private async Task<DateTime?> CalculateNextExecutionAsync(Automation automation, DateTime from)
    {
        if (automation.Interval != null)
        {
            return from.Add(automation.Interval.ToTimeSpan());
        }

        if (string.IsNullOrEmpty(automation.Cron))
        {
            return null;
        }

        var timeZone = await GetTimeZoneAsync(automation.UserId);

        return CronExpression.Parse(automation.Cron).GetNextOccurrence(from, timeZone);
    }

    // The owner's time zone is what the agent worker used for the cron, so the server keeps the same cadence.
    private async Task<TimeZoneInfo> GetTimeZoneAsync(Guid userId)
    {
        if (_timeZones.TryGetValue(userId, out var cached))
        {
            return cached;
        }

        var timeZone = TimeZoneInfo.Utc;

        try
        {
            var timeZoneId = await _settingManager.GetOrNullForUserAsync(TimingSettingNames.TimeZone, userId);

            if (!string.IsNullOrWhiteSpace(timeZoneId))
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // An unknown time zone falls back to UTC, like the clock provider does.
        }

        _timeZones[userId] = timeZone;

        return timeZone;
    }
}