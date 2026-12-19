using System;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using Hangfire;
using Hangfire.States;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Uow;

namespace OmniAgent.BackgroundJobs;

public class HangfireJobManager : IHangfireJobManager, ISingletonDependency
{
    private readonly Lazy<IBackgroundJobClient> _cachedClient = new(() => new BackgroundJobClient(), isThreadSafe: true);

    private readonly IUnitOfWorkManager _unitOfWorkManager;

    private IBackgroundJobClient DefaultClient => _cachedClient.Value;

    public HangfireJobManager(IUnitOfWorkManager unitOfWorkManager)
    {
        _unitOfWorkManager = unitOfWorkManager;
    }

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

        if (_unitOfWorkManager.Current is { } unitOfWork)
        {
            unitOfWork.OnCompleted(
                () =>
                {
                    Create(jobMethodCall, queue, delay);

                    return Task.CompletedTask;
                }
            );

            return Task.FromResult(string.Empty);
        }

        return Task.FromResult(Create(jobMethodCall, queue, delay));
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

    private string Create<TJob>(Expression<Action<HangfireJobExecutionAdapter<TJob>>> jobMethodCall, string queue, TimeSpan? delay) =>
        delay.HasValue
            ? DefaultClient.Create(jobMethodCall, new ScheduledState(delay.Value))
            : DefaultClient.Create(jobMethodCall, new EnqueuedState(queue));
}