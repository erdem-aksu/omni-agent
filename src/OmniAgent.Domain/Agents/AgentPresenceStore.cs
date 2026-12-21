using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Agents;

/// <summary>
/// Keeps the live agent connections in the shared distributed cache so presence survives a restart
/// of any host and every instance sees the same state.
/// </summary>
public class AgentPresenceStore : IAgentPresenceStore, ISingletonDependency
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(5);

    private readonly IDistributedCache<AgentPresenceCacheItem, Guid> _cache;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly ILogger<AgentPresenceStore> _logger;

    public AgentPresenceStore(
        IDistributedCache<AgentPresenceCacheItem, Guid> cache,
        IAbpDistributedLock distributedLock,
        ILogger<AgentPresenceStore> logger)
    {
        _cache = cache;
        _distributedLock = distributedLock;
        _logger = logger;
    }

    public async Task<AgentPresenceStatus> GetStatusAsync(Guid agentId)
    {
        var item = await _cache.GetAsync(agentId);

        if (item == null)
        {
            return AgentPresenceStatus.Unknown;
        }

        return item.Connections.Count > 0 ? AgentPresenceStatus.Online : AgentPresenceStatus.Offline;
    }

    public Task SetOnlineAsync(Guid agentId, string connectionId) =>
        UpdateAsync(agentId, connections => connections[connectionId] = DateTimeOffset.UtcNow);

    public Task SetOfflineAsync(Guid agentId, string connectionId) =>
        UpdateAsync(agentId, connections => connections.Remove(connectionId));

    private async Task UpdateAsync(Guid agentId, Action<Dictionary<string, DateTimeOffset>> update)
    {
        await using var handle = await _distributedLock.TryAcquireAsync($"{nameof(AgentPresenceStore)}:{agentId:N}", LockTimeout);

        if (handle == null)
        {
            _logger.LogWarning("Presence lock of agent {AgentId} could not be acquired; updating without it", agentId);
        }

        var item = await _cache.GetAsync(agentId) ?? new AgentPresenceCacheItem();

        update(item.Connections);

        await _cache.SetAsync(agentId, item, new DistributedCacheEntryOptions());
    }
}