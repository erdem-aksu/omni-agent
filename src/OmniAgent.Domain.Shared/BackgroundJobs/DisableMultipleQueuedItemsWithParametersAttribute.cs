using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Hashing;
using System.Linq;
using System.Text;
using OmniAgent.Extensions;
using Hangfire.Client;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;

namespace OmniAgent.BackgroundJobs;

public class DisableMultipleQueuedItemsWithParametersAttribute : JobFilterAttribute, IClientFilter, IApplyStateFilter
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromMinutes(1);

    private readonly int _timeoutInSeconds;

    private readonly string? _resource;

    public DisableMultipleQueuedItemsWithParametersAttribute(int timeoutInSeconds, string? resource = null)
    {
        if (timeoutInSeconds < 0)
        {
            throw new ArgumentException("Timeout argument value should be greater than zero.");
        }

        _timeoutInSeconds = timeoutInSeconds;
        _resource = resource;
    }

    public void OnCreating(CreatingContext context)
    {
        if (!AddFingerprintIfNotExists(context.Connection, context.Job))
        {
            context.Canceled = true;
        }
    }

    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        if (context.BackgroundJob.Job == null || !new [] {DeletedState.StateName, FailedState.StateName, SucceededState.StateName}.Contains(context.NewState?.Name))
        {
            return;
        }

        RemoveFingerprint(context.Connection, context.BackgroundJob.Job);
    }

    private bool AddFingerprintIfNotExists(IStorageConnection connection, Job job)
    {
        var timeout = TimeSpan.FromSeconds(_timeoutInSeconds);

        try
        {
            using (connection.AcquireDistributedLock(GetFingerprintLockKey(job), LockTimeout))
            {
                var fingerprint = connection.GetAllEntriesFromHash(GetFingerprintKey(job));

                if (fingerprint != null &&
                    fingerprint.ContainsKey("Timestamp") &&
                    DateTimeOffset.TryParse(fingerprint["Timestamp"], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp) &&
                    DateTimeOffset.UtcNow <= timestamp.Add(timeout))
                {
                    // Actual fingerprint found, returning.
                    return false;
                }

                // Fingerprint does not exist, it is invalid (no `Timestamp` key),
                // or it is not actual (timeout expired).
                connection.SetRangeInHash(
                    GetFingerprintKey(job),
                    new Dictionary<string, string>
                    {
                        { "Timestamp", DateTimeOffset.UtcNow.ToString("o") }
                    }
                );

                return true;
            }
        }
        catch (DistributedLockTimeoutException)
        {
            return false;
        }
    }

    private void RemoveFingerprint(IStorageConnection connection, Job job)
    {
        using (connection.AcquireDistributedLock(GetFingerprintLockKey(job), LockTimeout))
        using (var transaction = connection.CreateWriteTransaction())
        {
            transaction.RemoveHash(GetFingerprintKey(job));
            transaction.Commit();
        }
    }

    private string GetFingerprintLockKey(Job job)
    {
        return $"{GetFingerprintKey(job)}:lock";
    }

    private string GetFingerprintKey(Job job)
    {
        return $"fingerprint:queuefilter:{GetFingerprint(job)}";
    }

    private string GetFingerprint(Job job)
    {
        if (job.Type == null || job.Method == null)
        {
            return string.Empty;
        }

        string parameters;

        if (!string.IsNullOrEmpty(_resource))
        {
            parameters = job.Args.FirstOrDefault().ToKeyValueString().Aggregate(_resource, (current, arg) => current.Replace($"{{{arg.Key}}}", arg.Value?.ToString()));
        }
        else
        {
#pragma warning disable CS0618
            parameters = string.Join(".", job.Arguments);
#pragma warning restore CS0618
        }

        var payload = $"{job.Type.FullName}.{job.Method.Name}.{parameters}";

        var fingerprint = string.Concat(XxHash64.Hash(Encoding.UTF8.GetBytes(payload)).Select(x => x.ToString("X2")));

        return fingerprint;
    }

    void IClientFilter.OnCreated(CreatedContext context)
    {
    }

    void IApplyStateFilter.OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
    }
}