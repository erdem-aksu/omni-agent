using System;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Hubs;

/// <summary>
/// Wakes the dispatch loop when a target agent connects, so a pending step does not wait for the next poll.
/// </summary>
public class AutomationDispatchSignal : ISingletonDependency
{
    public static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(3);

    private const int MaxPendingSignals = 1000;

    private readonly SemaphoreSlim _semaphore = new(0, int.MaxValue);

    public void Notify()
    {
        if (_semaphore.CurrentCount < MaxPendingSignals)
        {
            _semaphore.Release();
        }
    }

    public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        _semaphore.WaitAsync(timeout, cancellationToken);
}