using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Blazor.Hubs;

public class AutomationDispatchWorker : BackgroundWorkerBase
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly AutomationDispatchSignal _signal;

    private Task? _dispatchTask;

    public AutomationDispatchWorker(
        IServiceScopeFactory serviceScopeFactory,
        IAbpDistributedLock distributedLock,
        AutomationDispatchSignal signal)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _distributedLock = distributedLock;
        _signal = signal;
    }

    public override async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await base.StartAsync(cancellationToken);
        _dispatchTask = DispatchLoopAsync(StoppingTokenSource.Token);
    }

    public override async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await StoppingTokenSource.CancelAsync();

        if (_dispatchTask != null)
        {
            try
            {
                await _dispatchTask;
            }
            catch (OperationCanceledException)
            {
                // ignore
            }
        }

        await base.StopAsync(cancellationToken);
    }

    private async Task DispatchLoopAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var dispatched = 0;

                try
                {
                    await using var handle = await _distributedLock.TryAcquireAsync(
                        nameof(AutomationDispatchWorker),
                        cancellationToken: stoppingToken
                    );

                    if (handle != null)
                    {
                        await using var scope = _serviceScopeFactory.CreateAsyncScope();
                        var loop = scope.ServiceProvider.GetRequiredService<AutomationDispatchLoop>();

                        dispatched = await loop.DispatchOnceAsync(stoppingToken);
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    Logger.LogWarning(ex, "Automation dispatch iteration failed");
                }

                if (dispatched == 0)
                {
                    await _signal.WaitAsync(AutomationDispatchSignal.IdleDelay, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // ignore
        }
    }
}