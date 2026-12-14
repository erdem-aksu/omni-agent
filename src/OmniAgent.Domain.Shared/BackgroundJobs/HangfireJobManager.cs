using System;
using System.Reflection;
using System.Threading.Tasks;
using Hangfire;
using Hangfire.States;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.BackgroundJobs;

public class HangfireJobManager : IHangfireJobManager, ISingletonDependency
{
    private readonly Lazy<IBackgroundJobClient> _cachedClient = new(() => new BackgroundJobClient(), isThreadSafe: true);

    private IBackgroundJobClient DefaultClient => _cachedClient.Value;

    public Task<string> EnqueueAsync<TJob>(object? args = null, string queue = "default", TimeSpan? delay = null)
    {
        var jobType = typeof(TJob);

        BackgroundJobArgsHelper.EnsureJobArgsType(jobType, args, out var jobArgsType);

        var queueAttr = jobType.GetCustomAttribute<QueueAttribute>(false);

        if (queueAttr != null && queue == "default")
        {
            queue = !string.IsNullOrEmpty(queueAttr.Queue) ? queueAttr.Queue : queue;
        }

        var jobMethodCall = BackgroundJobArgsHelper.CreateJobMethodExpression<TJob>(args, jobArgsType);

        var jobUniqueIdentifier = !delay.HasValue
            ? DefaultClient.Create(jobMethodCall, new EnqueuedState(queue))
            : DefaultClient.Create(jobMethodCall, new ScheduledState(delay.Value));

        return Task.FromResult(jobUniqueIdentifier);
    }

    public Task<bool> DeleteAsync(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId))
        {
            throw new ArgumentNullException(nameof(jobId));
        }

        var successfulDeletion = DefaultClient.Delete(jobId);

        return Task.FromResult(successfulDeletion);
    }
}