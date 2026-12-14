using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Blazor.Services;

public class TelegramApprovalWorker : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly ILogger<TelegramApprovalWorker> _logger;

    public TelegramApprovalWorker(
        IServiceScopeFactory serviceScopeFactory,
        IAbpDistributedLock distributedLock,
        ILogger<TelegramApprovalWorker> logger)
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

            try
            {
                // Telegram allows one poller per bot, so only the instance holding the lock runs a cycle.
                await using var handle = await _distributedLock.TryAcquireAsync("TelegramApprovalBot", cancellationToken: stoppingToken);

                if (handle != null)
                {
                    await using var scope = _serviceScopeFactory.CreateAsyncScope();
                    polled = await scope.ServiceProvider
                        .GetRequiredService<TelegramApprovalProcessor>()
                        .RunOnceAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning("Telegram approval cycle failed: {Error}", ex.GetType().Name);
            }

            if (!polled)
            {
                await Task.Delay(IdleDelay, stoppingToken);
            }
        }
    }
}