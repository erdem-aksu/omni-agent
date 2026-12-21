using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Xunit;

namespace OmniAgent.Blazor.Hubs;

public class AutomationDispatchWorkerTests : OmniAgentTestBase<OmniAgentTestBaseModule>
{
    [Fact]
    public async Task Start_and_stop_should_complete_without_hanging()
    {
        var worker = new AutomationDispatchWorker(
            GetRequiredService<IServiceScopeFactory>(),
            Substitute.For<IAbpDistributedLock>(),
            new AutomationDispatchSignal()
        )
        {
            LazyServiceProvider = GetRequiredService<IAbpLazyServiceProvider>(),
            ServiceProvider = ServiceProvider
        };

        await worker.StartAsync();

        await worker.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
    }
}