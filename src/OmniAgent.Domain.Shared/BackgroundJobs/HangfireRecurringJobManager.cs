using System;
using System.Reflection;
using System.Threading.Tasks;
using Hangfire;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.BackgroundJobs;

public class HangfireRecurringJobManager : IHangfireRecurringJobManager, IScopedDependency
{
    public Task RecurAsync<TJob>(
        string cronExpression,
        object? args = null,
        string? jobId = null,
        TimeZoneInfo? timeZone = null,
        string queue = "default")
    {
        var jobType = typeof(TJob);

        BackgroundJobArgsHelper.EnsureJobArgsType(jobType, args, out var jobArgsType);

        var queueAttr = jobType.GetCustomAttribute<QueueAttribute>(false);

        if (queueAttr != null && queue == "default")
        {
            queue = !string.IsNullOrEmpty(queueAttr.Queue) ? queueAttr.Queue : queue;
        }

        jobId ??= jobType.Name;

        var jobMethodCall = BackgroundJobArgsHelper.CreateJobMethodExpression<TJob>(args, jobArgsType);

        RecurringJob.AddOrUpdate(
            jobId,
            queue,
            jobMethodCall,
            cronExpression,
            new RecurringJobOptions
            {
                TimeZone = timeZone ?? TimeZoneInfo.Utc
            }
        );

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId))
        {
            throw new ArgumentNullException(nameof(jobId));
        }

        RecurringJob.RemoveIfExists(jobId);

        return Task.CompletedTask;
    }

    public Task TriggerAsync(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId))
        {
            throw new ArgumentNullException(nameof(jobId));
        }

        RecurringJob.TriggerJob(jobId);

        return Task.CompletedTask;
    }
}