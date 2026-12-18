using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents.Approvals;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Blazor.Services;

public class ApprovalChannelWorker : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly ILogger<ApprovalChannelWorker> _logger;

    public ApprovalChannelWorker(
        IServiceScopeFactory serviceScopeFactory,
        IAbpDistributedLock distributedLock,
        ILogger<ApprovalChannelWorker> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _distributedLock = distributedLock;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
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
                        _logger.LogWarning("Approval cycle of {Channel} failed: {Error}", channel.Name, ex.GetType().Name);
                    }
                }
            }

            if (!polled)
            {
                await Task.Delay(IdleDelay, stoppingToken);
            }
        }
    }
}