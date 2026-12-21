using System;
using System.Threading;
using Microsoft.Extensions.Configuration;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Workers;

public class AgentStepCapacityGuard : ISingletonDependency, IDisposable
{
    private readonly SemaphoreSlim _semaphore;

    public AgentStepCapacityGuard(IConfiguration configuration)
    {
        _semaphore = new SemaphoreSlim(
            Math.Clamp(configuration.GetValue("Agent:MaxConcurrentAutomations", 5), 1, 20)
        );
    }

    public bool TryAcquire() => _semaphore.Wait(0);

    public void Release() => _semaphore.Release();

    public void Dispose() => _semaphore.Dispose();
}