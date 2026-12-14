using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Threading;

namespace OmniAgent.BackgroundJobs;

public class HangfireJobExecutionAdapter<TJob>
{
    private BackgroundJobOptions Options { get; }
    private IServiceScopeFactory ServiceScopeFactory { get; }
    private ILogger<HangfireJobExecutionAdapter<TJob>> Logger { get; }

    public HangfireJobExecutionAdapter(
        IOptions<BackgroundJobOptions> options,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<HangfireJobExecutionAdapter<TJob>> logger)
    {
        Options = options.Value;
        ServiceScopeFactory = serviceScopeFactory;
        Logger = logger;
    }

    public async Task ExecuteAsync<TArgs>(TArgs? args = default, CancellationToken cancellationToken = default)
    {
        if (!Options.IsJobExecutionEnabled)
        {
            throw new ArgumentException(
                "Background job execution is disabled. " +
                "This method should not be called! " +
                "If you want to enable the background job execution, " +
                $"set {nameof(BackgroundJobOptions)}.{nameof(BackgroundJobOptions.IsJobExecutionEnabled)} to true! "
                + "If you've intentionally disabled job execution and this seems a bug, please report it."
            );
        }

        var jobType = typeof(TJob);
        object? jobArgs = args;

        BackgroundJobArgsHelper.EnsureJobArgsType(jobType, args, out var jobArgsType);

        object? job;

        using var scope = ServiceScopeFactory.CreateScope();

        try
        {
            job = ActivatorUtilities.GetServiceOrCreateInstance(scope.ServiceProvider, jobType)
                  ?? throw new ArgumentException("The job type is not registered to DI: " + jobType);
        }
        catch (Exception ex)
        {
            throw new ArgumentException("The job type could not be created: " + jobType, ex);
        }

        jobType = job.GetType();

        var jobExecuteMethod = jobType.GetMethod(nameof(IBackgroundJob.Execute), jobArgsType != null ? [jobArgsType] : []) ??
                               jobType.GetMethod(nameof(IAsyncBackgroundJob.ExecuteAsync), jobArgsType != null ? [jobArgsType] : []);

        if (jobExecuteMethod == null)
        {
            throw new ArgumentException(
                $"Given job type does not implement {typeof(IBackgroundJob<>).Name} or {typeof(IAsyncBackgroundJob<>).Name}. " +
                "The job type was: " + jobType
            );
        }

        try
        {
            var cancellationTokenProvider = scope.ServiceProvider.GetRequiredService<ICancellationTokenProvider>();

            using (cancellationTokenProvider.Use(cancellationToken))
            {
                if (jobExecuteMethod.Name is nameof(IAsyncBackgroundJob.ExecuteAsync))
                {
                    await (Task) jobExecuteMethod.Invoke(job, jobArgsType != null ? [jobArgs] : null)!;
                }
                else
                {
                    jobExecuteMethod.Invoke(job, jobArgsType != null ? [jobArgs] : null);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "{JobType} background job execution is failed.", jobType.Name);

            throw new BackgroundJobExecutionException($"A background job execution is failed. {ex.Message}", ex)
            {
                JobType = jobType.AssemblyQualifiedName ?? jobType.Name,
                JobArgs = args
            };
        }
    }
}