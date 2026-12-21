using System;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Agents;

// Claiming, applying a result and cancelling all rewrite run and step state, which has no
// concurrency token, so they take turns.
internal static class AutomationRunStateLock
{
    private static readonly TimeSpan AcquireTimeout = TimeSpan.FromMinutes(1);

    public static async Task<IAbpDistributedLockHandle> AcquireRunStateAsync(
        this IAbpDistributedLock distributedLock,
        CancellationToken cancellationToken = default) =>
        await distributedLock.TryAcquireAsync(nameof(AutomationRunStateLock), AcquireTimeout, cancellationToken)
        ?? throw new TimeoutException("The automation run state lock could not be acquired.");
}