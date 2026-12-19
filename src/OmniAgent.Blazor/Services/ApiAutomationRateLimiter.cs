using System;
using System.Threading.RateLimiting;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

public class ApiAutomationRateLimiter : ISingletonDependency, IDisposable
{
    private readonly PartitionedRateLimiter<Guid> _limiter = PartitionedRateLimiter.Create<Guid, Guid>(
        automationId => RateLimitPartition.GetSlidingWindowLimiter(
            automationId,
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6
            }
        )
    );

    public bool TryAcquire(Guid automationId)
    {
        using var lease = _limiter.AttemptAcquire(automationId);

        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}