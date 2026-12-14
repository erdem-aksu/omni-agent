using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Hubs;

public class AgentConnectionManager : ISingletonDependency
{
    private readonly ConcurrentDictionary<Guid, (Guid? UserId, string ConnectionId)> _agentConnectionInfo = new();
    private readonly ConcurrentDictionary<string, Guid> _connectionToAgent = new();
    private readonly ConcurrentDictionary<Guid, HashSet<string>> _userToConnections = new();

    public void AddConnection(string connectionId, Guid agentId, Guid? userId = null)
    {
        Check.NotNullOrEmpty(connectionId, nameof(connectionId));

        _agentConnectionInfo[agentId] = (userId, connectionId);
        _connectionToAgent[connectionId] = agentId;

        if (userId.HasValue)
        {
            _userToConnections.GetOrAdd(userId.Value, _ => []).Add(connectionId);
        }
    }

    public void RemoveConnection(string connectionId)
    {
        if (string.IsNullOrEmpty(connectionId))
        {
            return;
        }

        if (!_connectionToAgent.TryRemove(connectionId, out var agentId))
        {
            return;
        }

        if (!_agentConnectionInfo.TryRemove(agentId, out var data) || !data.UserId.HasValue)
        {
            return;
        }

        if (!_userToConnections.TryGetValue(data.UserId.Value, out var connections))
        {
            return;
        }

        connections.Remove(connectionId);
        if (connections.Count == 0)
        {
            _userToConnections.TryRemove(data.UserId.Value, out _);
        }
    }

    public (Guid? UserId, Guid AgentId)? GetUserAndAgentId(string connectionId)
    {
        if (string.IsNullOrEmpty(connectionId))
        {
            return null;
        }

        if (_connectionToAgent.TryGetValue(connectionId, out var agentId) &&
            _agentConnectionInfo.TryGetValue(agentId, out var data))
        {
            return (data.UserId, agentId);
        }

        return null;
    }

    public string? GetConnectionId(Guid agentId)
    {
        return _agentConnectionInfo.TryGetValue(agentId, out var data) ? data.ConnectionId : null;
    }

    public IEnumerable<string> GetConnectionsForUser(Guid userId)
    {
        return _userToConnections.TryGetValue(userId, out var connections) ? connections : Enumerable.Empty<string>();
    }
}