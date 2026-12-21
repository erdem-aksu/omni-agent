using System;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace OmniAgent.Hubs;

public class AutomationDispatchSignalTests
{
    [Fact]
    public async Task A_signal_should_wake_the_local_waiter_without_redis()
    {
        using var signal = new AutomationDispatchSignal();

        signal.Notify();

        (await signal.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_signal_should_be_published_on_the_shared_channel()
    {
        var (signal, subscriber, _) = CreateRedisSignal();

        using (signal)
        {
            signal.Notify();

            await subscriber.Received(1).PublishAsync(
                Arg.Is<RedisChannel>(channel => channel == RedisChannel.Literal(AutomationDispatchSignal.ChannelName)),
                Arg.Any<RedisValue>(),
                Arg.Any<CommandFlags>()
            );
        }
    }

    [Fact]
    public async Task A_signal_from_another_instance_should_wake_the_waiter()
    {
        var (signal, _, handler) = CreateRedisSignal();

        using (signal)
        {
            handler.ShouldNotBeNull();
            handler(RedisChannel.Literal(AutomationDispatchSignal.ChannelName), RedisValue.EmptyString);

            (await signal.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldBeTrue();
        }
    }

    private static (AutomationDispatchSignal Signal, ISubscriber Subscriber, Action<RedisChannel, RedisValue>? Handler) CreateRedisSignal()
    {
        Action<RedisChannel, RedisValue>? handler = null;
        var subscriber = Substitute.For<ISubscriber>();
        subscriber.When(x => x.Subscribe(Arg.Any<RedisChannel>(), Arg.Any<Action<RedisChannel, RedisValue>>()))
            .Do(call => handler = call.Arg<Action<RedisChannel, RedisValue>>());
        subscriber.PublishAsync(Arg.Any<RedisChannel>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(1L));
        var multiplexer = Substitute.For<IConnectionMultiplexer>();
        multiplexer.GetSubscriber().Returns(subscriber);

        return (new AutomationDispatchSignal(multiplexer), subscriber, handler);
    }
}