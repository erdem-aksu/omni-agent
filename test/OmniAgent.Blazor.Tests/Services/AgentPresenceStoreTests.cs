using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OmniAgent.Agents;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.DistributedLocking;
using Xunit;

namespace OmniAgent.Services;

public class AgentPresenceStoreTests
{
    private readonly Dictionary<Guid, AgentPresenceCacheItem> _items = [];
    private readonly IDistributedCache<AgentPresenceCacheItem, Guid> _cache = Substitute.For<IDistributedCache<AgentPresenceCacheItem, Guid>>();
    private readonly IAbpDistributedLock _distributedLock = Substitute.For<IAbpDistributedLock>();
    private readonly AgentPresenceStore _store;

    public AgentPresenceStoreTests()
    {
        _distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAbpDistributedLockHandle>());
        _cache.GetAsync(Arg.Any<Guid>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(Clone(_items.GetValueOrDefault(call.Arg<Guid>()))));
        _cache.SetAsync(
                Arg.Any<Guid>(),
                Arg.Any<AgentPresenceCacheItem>(),
                Arg.Any<DistributedCacheEntryOptions?>(),
                Arg.Any<bool?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                _items[call.Arg<Guid>()] = Clone(call.Arg<AgentPresenceCacheItem>())!;
                return Task.CompletedTask;
            });
        _store = new AgentPresenceStore(_cache, _distributedLock, Substitute.For<ILogger<AgentPresenceStore>>());
    }

    [Fact]
    public async Task An_agent_without_a_cached_connection_should_be_unknown()
    {
        (await _store.GetStatusAsync(Guid.NewGuid())).ShouldBe(AgentPresenceStatus.Unknown);
    }

    [Fact]
    public async Task A_connection_should_mark_the_agent_online_until_it_disconnects()
    {
        var agentId = Guid.NewGuid();

        await _store.SetOnlineAsync(agentId, "connection-1");
        (await _store.GetStatusAsync(agentId)).ShouldBe(AgentPresenceStatus.Online);

        await _store.SetOfflineAsync(agentId, "connection-1");
        (await _store.GetStatusAsync(agentId)).ShouldBe(AgentPresenceStatus.Offline);
    }

    [Fact]
    public async Task The_agent_should_stay_online_while_another_connection_exists()
    {
        var agentId = Guid.NewGuid();

        await _store.SetOnlineAsync(agentId, "connection-1");
        await _store.SetOnlineAsync(agentId, "connection-2");
        await _store.SetOfflineAsync(agentId, "connection-1");

        (await _store.GetStatusAsync(agentId)).ShouldBe(AgentPresenceStatus.Online);
    }

    [Fact]
    public async Task A_stale_connection_should_not_take_the_agent_offline()
    {
        var agentId = Guid.NewGuid();

        await _store.SetOnlineAsync(agentId, "connection-1");
        await _store.SetOfflineAsync(agentId, "connection-2");

        (await _store.GetStatusAsync(agentId)).ShouldBe(AgentPresenceStatus.Online);
    }

    [Fact]
    public async Task An_update_should_still_apply_when_the_lock_is_not_acquired()
    {
        var agentId = Guid.NewGuid();
        _distributedLock.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IAbpDistributedLockHandle?>(null));

        await _store.SetOnlineAsync(agentId, "connection-1");

        (await _store.GetStatusAsync(agentId)).ShouldBe(AgentPresenceStatus.Online);
    }

    private static AgentPresenceCacheItem? Clone(AgentPresenceCacheItem? item) =>
        item == null
            ? null
            : new AgentPresenceCacheItem { Connections = new Dictionary<string, DateTimeOffset>(item.Connections) };
}