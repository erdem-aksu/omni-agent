using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Hubs;

/// <summary>
/// Wakes the dispatch loop when a target agent connects, so a pending step does not wait for the next poll.
/// The wake goes through Redis pub/sub so every host instance reacts, not only the one the agent connected to.
/// </summary>
public class AutomationDispatchSignal : ISingletonDependency, IDisposable
{
    public static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(3);

    public const string ChannelName = "OmniAgent:AutomationDispatch";

    private const int MaxPendingSignals = 1000;

    private readonly SemaphoreSlim _semaphore = new(0, int.MaxValue);
    private readonly ISubscriber? _subscriber;
    private readonly ILogger<AutomationDispatchSignal>? _logger;

    public AutomationDispatchSignal(
        IConnectionMultiplexer? connectionMultiplexer = null,
        ILogger<AutomationDispatchSignal>? logger = null)
    {
        _logger = logger;

        if (connectionMultiplexer == null)
        {
            return;
        }

        _subscriber = connectionMultiplexer.GetSubscriber();
        _subscriber.Subscribe(RedisChannel.Literal(ChannelName), (_, _) => Wake());
    }

    public void Notify()
    {
        Wake();

        if (_subscriber != null)
        {
            _ = PublishAsync();
        }
    }

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        _semaphore.WaitAsync(timeout, cancellationToken);

    public void Dispose() => _subscriber?.Unsubscribe(RedisChannel.Literal(ChannelName));

    private async Task PublishAsync()
    {
        try
        {
            await _subscriber!.PublishAsync(RedisChannel.Literal(ChannelName), RedisValue.EmptyString);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to publish the automation dispatch signal");
        }
    }

    private void Wake()
    {
        if (_semaphore.CurrentCount < MaxPendingSignals)
        {
            _semaphore.Release();
        }
    }
}