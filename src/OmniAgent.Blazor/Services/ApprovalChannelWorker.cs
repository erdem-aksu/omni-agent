using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Approvals;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Blazor.Services;

public class ApprovalChannelWorker : BackgroundWorkerBase
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IAbpDistributedLock _distributedLock;

    private Task? _pollTask;

    public ApprovalChannelWorker(
        IServiceScopeFactory serviceScopeFactory,
        IAbpDistributedLock distributedLock)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _distributedLock = distributedLock;
    }

    public override async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await base.StartAsync(cancellationToken);
        _pollTask = PollLoopAsync(StoppingTokenSource.Token);
    }

    public override async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await StoppingTokenSource.CancelAsync();

        if (_pollTask != null)
        {
            try
            {
                await _pollTask;
            }
            catch (OperationCanceledException)
            {
                // ignore
            }
        }

        await base.StopAsync(cancellationToken);
    }

    private async Task PollLoopAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var polled = false;

                await using (var scope = _serviceScopeFactory.CreateAsyncScope())
                {
                    var processor = scope.ServiceProvider.GetRequiredService<ApprovalChannelProcessor>();

                    foreach (var channel in scope.ServiceProvider.GetServices<IApprovalChannel>())
                    {
                        try
                        {
                            // A channel such as a Telegram bot allows one poller, so only the instance holding the lock runs it.
                            await using var handle = await _distributedLock.TryAcquireAsync(
                                $"ApprovalChannel:{channel.Name}",
                                cancellationToken: stoppingToken
                            );

                            if (handle != null && await processor.RunOnceAsync(channel, stoppingToken))
                            {
                                polled = true;
                            }
                        }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        {
                            Logger.LogWarning("Approval cycle of {Channel} failed: {Error}", channel.Name, ex.GetType().Name);
                        }
                    }
                }

                if (!polled)
                {
                    await Task.Delay(IdleDelay, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // ignore
        }
    }
}