using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Hubs;

public class AgentConnectionManager : ISingletonDependency
{
    private readonly object _lock = new();
    private readonly ConcurrentDictionary<Guid, (Guid? UserId, string ConnectionId, bool SupportsMultipleAttachments)> _agentConnectionInfo = new();
    private readonly ConcurrentDictionary<string, Guid> _connectionToAgent = new();
    private readonly ConcurrentDictionary<Guid, HashSet<string>> _userToConnections = new();

    /// <summary>
    /// The latest connection of an agent replaces the previous one.
    /// </summary>
    /// <returns>The connection id that was replaced, or null.</returns>
    public string? AddConnection(
        string connectionId,
        Guid agentId,
        Guid? userId = null,
        bool supportsMultipleAttachments = false)
    {
        Check.NotNullOrEmpty(connectionId, nameof(connectionId));

        lock (_lock)
        {
            string? replacedConnectionId = null;

            if (_agentConnectionInfo.TryGetValue(agentId, out var existing) && existing.ConnectionId != connectionId)
            {
                replacedConnectionId = existing.ConnectionId;
                _connectionToAgent.TryRemove(existing.ConnectionId, out _);
                RemoveUserConnection(existing.UserId, existing.ConnectionId);
            }

            _agentConnectionInfo[agentId] = (userId, connectionId, supportsMultipleAttachments);
            _connectionToAgent[connectionId] = agentId;

            if (userId.HasValue)
            {
                _userToConnections.GetOrAdd(userId.Value, _ => []).Add(connectionId);
            }

            return replacedConnectionId;
        }
    }

    /// <returns>True when the connection was the active connection of its agent.</returns>
    public bool RemoveConnection(string connectionId)
    {
        if (string.IsNullOrEmpty(connectionId))
        {
            return false;
        }

        lock (_lock)
        {
            if (!_connectionToAgent.TryRemove(connectionId, out var agentId)
                || !_agentConnectionInfo.TryGetValue(agentId, out var data)
                || data.ConnectionId != connectionId)
            {
                return false;
            }

            _agentConnectionInfo.TryRemove(agentId, out _);
            RemoveUserConnection(data.UserId, connectionId);

            return true;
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

    public bool SupportsMultipleAttachments(Guid agentId) =>
        _agentConnectionInfo.TryGetValue(agentId, out var data) && data.SupportsMultipleAttachments;

    public IEnumerable<string> GetConnectionsForUser(Guid userId)
    {
        lock (_lock)
        {
            return _userToConnections.TryGetValue(userId, out var connections) ? connections.ToList() : [];
        }
    }

    private void RemoveUserConnection(Guid? userId, string connectionId)
    {
        if (!userId.HasValue || !_userToConnections.TryGetValue(userId.Value, out var connections))
        {
            return;
        }

        connections.Remove(connectionId);

        if (connections.Count == 0)
        {
            _userToConnections.TryRemove(userId.Value, out _);
        }
    }
}