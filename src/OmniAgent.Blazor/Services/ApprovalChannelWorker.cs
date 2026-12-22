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
                if (!await PollAllAsync(stoppingToken))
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

    private async Task<bool> PollAllAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _serviceScopeFactory.CreateAsyncScope();

            var cycles = (await scope.ServiceProvider.GetRequiredService<ApprovalChannelManager>().GetListAsync())
                .ConvertAll(x => PollAsync(x, cancellationToken));

            await Task.WhenAny(Task.WhenAll(cycles), Task.Delay(IdleDelay, cancellationToken));

            return cycles.Exists(x => x is { IsCompletedSuccessfully: true, Result: true });
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            Logger.LogWarning("Could not read the approval channels: {Error}", ex.GetType().Name);
            return false;
        }
    }

    private async Task<bool> PollAsync(ApprovalChannelAccount account, CancellationToken cancellationToken)
    {
        try
        {
            // Telegram allows one poller per bot, so only the lock holder polls it.
            await using var handle = await _distributedLock.TryAcquireAsync(
                $"ApprovalChannel:{account.Key}",
                cancellationToken: cancellationToken
            );

            if (handle == null)
            {
                return false;
            }

            await using var scope = _serviceScopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ApprovalChannelProcessor>().RunOnceAsync(account, cancellationToken);

            return true;
        }
        catch (Exception ex)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                Logger.LogWarning("Approval cycle of {Channel} failed: {Error}", account.Channel.Name, ex.GetType().Name);
            }

            return false;
        }
    }
}