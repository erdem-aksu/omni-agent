using System;
using System.IO.Hashing;
using System.Linq;
using System.Text;
using Hangfire.Common;
using Hangfire.Server;

#pragma warning disable CS0618

namespace OmniAgent.BackgroundJobs;

public class DisableConcurrentExecutionByWaitingWithParametersAttribute : JobFilterAttribute, IServerFilter
{
    private readonly int _timeoutInSeconds;

    public DisableConcurrentExecutionByWaitingWithParametersAttribute(int timeoutInSeconds)
    {
        if (timeoutInSeconds < 0)
        {
            throw new ArgumentException("Timeout argument value should be greater that zero.");
        }

        _timeoutInSeconds = timeoutInSeconds;
    }

    public void OnPerforming(PerformingContext context)
    {
        if (context.BackgroundJob.Job == null)
        {
            return;
        }

        var resource = GetResource(context.BackgroundJob.Job);

        var timeout = TimeSpan.FromSeconds(_timeoutInSeconds);

        try
        {
            var distributedLock = context.Connection.AcquireDistributedLock(resource, timeout);

            context.Items["DistributedLock"] = distributedLock;
        }
        catch
        {
            context.Canceled = true;
        }
    }

    public void OnPerformed(PerformedContext context)
    {
        if (!context.Items.ContainsKey("DistributedLock"))
        {
            throw new InvalidOperationException("Can not release a distributed lock: it was not acquired.");
        }

        var distributedLock = (IDisposable) context.Items["DistributedLock"];
        distributedLock?.Dispose();
    }

    private static string GetFingerprint(Job job)
    {
        var parameters = string.Empty;
        if (job.Arguments != null)
        {
            parameters = string.Join(".", job.Arguments);
        }

        if (job.Type == null || job.Method == null)
        {
            return string.Empty;
        }

        var payload = $"{job.Type.FullName}.{job.Method.Name}.{parameters}";

        var fingerprint = string.Concat(XxHash64.Hash(Encoding.UTF8.GetBytes(payload)).Select(x => x.ToString("X2")));

        return fingerprint;
    }

    private static string GetResource(Job job)
    {
        return GetFingerprint(job);
    }
}