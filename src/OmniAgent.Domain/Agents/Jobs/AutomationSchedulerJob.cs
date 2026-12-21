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
        var deadline = _clock.Now.Add(TimeSpan.FromSeconds(AutomationRunLimits.SchedulerTickBudgetSeconds));

        int backfilled;

        do
        {
            backfilled = await BackfillNextExecutionBatchAsync();
        } while (backfilled == AutomationRunLimits.SchedulerBatchSize && _clock.Now < deadline);

        var createdRunCount = 0;
        int processedCount;

        do
        {
            var (processed, created) = await EnqueueDueBatchAsync();
            processedCount = processed;
            createdRunCount += created;
        } while (processedCount == AutomationRunLimits.SchedulerBatchSize && _clock.Now < deadline);

        if (createdRunCount > 0)
        {
            _logger.LogInformation("Queued {RunCount} automation run(s) for due automations", createdRunCount);
        }
    }

    private async Task<int> BackfillNextExecutionBatchAsync()
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var now = _clock.Now;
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
            .NotCacheable()
        );

        foreach (var automation in unscheduled)
        {
            var scheduledFor = automation.LastExecution ?? automation.CreationTime;
            var next = await CalculateNextExecutionAsync(automation, scheduledFor, scheduledFor);
            var value = next ?? now.AddYears(1);

            await (await _automationRepository.GetQueryableAsync())
                .Where(x => x.Id == automation.Id && x.NextExecution == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.NextExecution, (DateTime?) value));
        }

        await unitOfWork.CompleteAsync();

        return unscheduled.Count;
    }

    private async Task<(int Processed, int Created)> EnqueueDueBatchAsync()
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var now = _clock.Now;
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
            .NotCacheable()
        );

        var createdRunCount = 0;

        foreach (var automation in due)
        {
            var observedNext = automation.NextExecution!.Value;
            var next = await CalculateNextExecutionAsync(automation, observedNext, now);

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

            if (claimed == 0 || next == null)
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

        await unitOfWork.CompleteAsync();

        return (due.Count, createdRunCount);
    }

    // The cadence stays anchored to the planned time: a backlog only delays the run, it does not shift the
    // schedule, and a long backlog is fast-forwarded to the first occurrence after notBefore instead of
    // replaying every missed occurrence.
    private async Task<DateTime?> CalculateNextExecutionAsync(Automation automation, DateTime scheduledFor, DateTime notBefore)
    {
        if (automation.Interval != null)
        {
            return GetNextIntervalOccurrence(scheduledFor, automation.Interval.ToTimeSpan(), notBefore);
        }

        if (string.IsNullOrEmpty(automation.Cron))
        {
            return null;
        }

        var timeZone = await GetTimeZoneAsync(automation.UserId);

        return CronExpression.Parse(automation.Cron).GetNextOccurrence(scheduledFor > notBefore ? scheduledFor : notBefore, timeZone);
    }

    private static DateTime? GetNextIntervalOccurrence(DateTime scheduledFor, TimeSpan interval, DateTime notBefore)
    {
        if (interval <= TimeSpan.Zero)
        {
            return null;
        }

        var elapsedTicks = notBefore.Ticks - scheduledFor.Ticks;
        var periods = elapsedTicks <= 0 ? 1 : elapsedTicks / interval.Ticks + 1;

        if (periods > (DateTime.MaxValue.Ticks - scheduledFor.Ticks) / interval.Ticks)
        {
            return null;
        }

        return scheduledFor.AddTicks(periods * interval.Ticks);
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