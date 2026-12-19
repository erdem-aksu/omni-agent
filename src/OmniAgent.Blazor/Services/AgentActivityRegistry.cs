using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Agents;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

public class AgentActivityRegistry : ISingletonDependency
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(90);

    private readonly ConcurrentDictionary<Guid, AgentActivityDto> _activities = new();

    public event Action<AgentActivityDto>? Updated;

    public void Report(AgentActivityDto activity)
    {
        if (activity.LastSeenUtc == default)
        {
            activity.LastSeenUtc = DateTime.UtcNow;
        }

        if (activity.SinceUtc == default)
        {
            activity.SinceUtc = activity.LastSeenUtc;
        }

        _activities[activity.AgentId] = activity;
        Updated?.Invoke(activity);
    }

    public void Remove(Guid agentId) => _activities.TryRemove(agentId, out _);

    public AgentActivityDto? Get(Guid agentId)
    {
        if (!_activities.TryGetValue(agentId, out var activity))
        {
            return null;
        }

        if (DateTime.UtcNow - activity.LastSeenUtc > StaleAfter)
        {
            _activities.TryRemove(agentId, out _);

            return null;
        }

        return activity;
    }

    public IReadOnlyList<AgentActivityDto> GetAll() =>
        _activities.Values.Where(x => DateTime.UtcNow - x.LastSeenUtc <= StaleAfter).ToList();
}