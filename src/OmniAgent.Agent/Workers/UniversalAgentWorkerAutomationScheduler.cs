using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cronos;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using OmniAgent.ObjectExtending;
using Volo.Abp.Localization;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerAutomationScheduler : ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; }

    private readonly IClock _clock;
    private readonly ITimezoneProvider _timezoneProvider;
    private readonly int _timerPeriod;

    private readonly List<AutomationDto> _scheduledAutomations = [];
    private AbpAsyncTimer? _scheduledAutomationsTimer;

    public UniversalAgentWorkerAutomationScheduler(
        IClock clock,
        ITimezoneProvider timezoneProvider,
        IConfiguration configuration,
        IAbpLazyServiceProvider lazyServiceProvider)
    {
        _clock = clock;
        _timezoneProvider = timezoneProvider;
        _timerPeriod = configuration.GetValue<int>("Agent:WorkerPeriod");
        LazyServiceProvider = lazyServiceProvider;
    }

    private UniversalAgentWorker Worker => LazyServiceProvider.LazyGetRequiredService<UniversalAgentWorker>();

    public IReadOnlyList<AutomationDto> ScheduledAutomations => _scheduledAutomations;

    public void AddScheduledAutomation(AutomationDto automation)
    {
        _scheduledAutomations.Add(automation);
    }

    public void ClearScheduledAutomations()
    {
        _scheduledAutomations.Clear();
    }

    public void StartTimer()
    {
        _scheduledAutomationsTimer = new AbpAsyncTimer
        {
            Period = _timerPeriod,
            Elapsed = async _ => await ProcessScheduledAutomationsAsync(Worker.WorkerStoppingToken)
        };

        _scheduledAutomationsTimer.Start(Worker.WorkerStoppingToken);
    }

    public void StopTimer(CancellationToken cancellationToken)
    {
        if (_scheduledAutomationsTimer != null)
        {
            try
            {
                _scheduledAutomationsTimer.Stop(cancellationToken);
            }
            catch
            {
                // ignored
            }
        }
    }

    private async Task ProcessScheduledAutomationsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var now = _clock.Now;
            var tasks = new List<Task>();

            foreach (var automation in _scheduledAutomations)
            {
                if (!IsScheduledAutomationReady(automation, now))
                {
                    continue;
                }

                var context = new AutomationExecutionContext
                {
                    Kernel = Worker.Kernel,
                    Automation = automation,
                    Agent = Worker.Agent,
                    IsDryRun = automation.DryRun,
                    ExecutionStartTime = now
                };

                tasks.Add(ProcessScheduledAutomationInternalAsync(automation, context, cancellationToken));
            }

            if (tasks.Count > 0)
            {
                await Task.WhenAll(tasks);
            }
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.ErrorInScheduledAutomationsProcessing"),
                p => p.AddProperty("Exception", ex.Message)
            );
        }
    }

    private async Task ProcessScheduledAutomationInternalAsync(AutomationDto automation, AutomationExecutionContext context, CancellationToken cancellationToken)
    {
        try
        {
            await Worker.EnqueueAutomationAsync(context, cancellationToken);
        }
        catch (Exception ex)
        {
            await Worker.CreateAgentLogAsync(
                L("AgentLog.ScheduledAutomationFailed"),
                p => p.AddProperty("AutomationName", automation.Name)
                    .AddProperty("Exception", ex.Message)
            );
            await Worker.UpdateAutomationStatusAsync(automation.Id, AutomationStatus.Failed);
        }
    }

    public bool IsScheduledAutomationReady(AutomationDto automation, DateTime now)
    {
        if (automation.StartDate.HasValue && automation.StartDate.Value > now)
        {
            return false;
        }

        if (automation.EndDate.HasValue && automation.EndDate.Value < now)
        {
            return false;
        }

        DateTime? nextRun = null;

        var lastRun = automation.LastExecution ?? automation.CreationTime;

        if (automation.Interval != null)
        {
            nextRun = lastRun.Add(automation.Interval.ToTimeSpan());
        }
        else if (!string.IsNullOrEmpty(automation.Cron))
        {
            nextRun = GetNextCronOccurrence(automation, lastRun);
        }

        return nextRun.HasValue && nextRun.Value <= now;
    }

    public DateTime? CalculateNextExecution(AutomationDto automation, DateTime now)
    {
        if (automation.Type != AutomationType.Scheduled)
        {
            return null;
        }

        if (automation.Interval != null)
        {
            return now.Add(automation.Interval.ToTimeSpan());
        }

        if (!string.IsNullOrEmpty(automation.Cron))
        {
            return GetNextCronOccurrence(automation, now);
        }

        return null;
    }

    public bool ShouldScheduleNextExecution(AutomationDto automation)
    {
        if (automation.EndDate.HasValue && _clock.Now >= automation.EndDate.Value)
        {
            return false;
        }

        return automation.Type == AutomationType.Scheduled &&
               (!string.IsNullOrEmpty(automation.Cron) || automation.Interval != null);
    }

    private DateTime? GetNextCronOccurrence(AutomationDto automation, DateTime fromUtc)
    {
        var timeZone = string.IsNullOrWhiteSpace(automation.TimeZone)
            ? TimeZoneInfo.Utc
            : _timezoneProvider.GetTimeZoneInfo(automation.TimeZone);

        return !string.IsNullOrEmpty(automation.Cron)
            ? CronExpression.Parse(automation.Cron).GetNextOccurrence(fromUtc, timeZone)
            : null;
    }

    private string L(string name)
    {
        return new FixedLocalizableString(name).Value;
    }
}