using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OmniAgent.Agents;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Xunit;

namespace OmniAgent.Hubs;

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

    [Fact]
    public async Task A_long_running_step_should_not_delay_claiming_another_run()
    {
        var longStep = CreateClaimedStep();
        var otherStep = CreateClaimedStep();
        var release = new TaskCompletionSource<int>();
        var otherSent = new TaskCompletionSource();
        var loop = Substitute.For<AutomationDispatchLoop>(new object[15].Select(_ => (object) null!).ToArray());
        loop.ClaimAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<List<AutomationDispatchLoop.ClaimedStep>>([longStep]),
                Task.FromResult<List<AutomationDispatchLoop.ClaimedStep>>([otherStep]),
                Task.FromResult<List<AutomationDispatchLoop.ClaimedStep>>([])
            );
        loop.DispatchAsync(Arg.Any<IReadOnlyList<AutomationDispatchLoop.ClaimedStep>>(), Arg.Any<CancellationToken>())
            .Returns(
                call =>
                {
                    if (call.Arg<IReadOnlyList<AutomationDispatchLoop.ClaimedStep>>().Contains(longStep))
                    {
                        return release.Task;
                    }

                    otherSent.TrySetResult();

                    return Task.FromResult(1);
                }
            );
        var distributedLock = Substitute.For<IAbpDistributedLock>();
        distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAbpDistributedLockHandle>());
        var services = new ServiceCollection().AddSingleton(loop).BuildServiceProvider();
        var worker = new AutomationDispatchWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            distributedLock,
            new AutomationDispatchSignal()
        )
        {
            LazyServiceProvider = GetRequiredService<IAbpLazyServiceProvider>(),
            ServiceProvider = ServiceProvider
        };

        await worker.StartAsync();
        await otherSent.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var stop = worker.StopAsync();
        stop.IsCompleted.ShouldBeFalse();
        release.SetResult(1);
        await stop.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static AutomationDispatchLoop.ClaimedStep CreateClaimedStep() =>
        new(new AutomationRun(Guid.NewGuid()), new AutomationStepRun(Guid.NewGuid()), new AgentStepDispatchDto());
}