using System;
using System.Collections.Concurrent;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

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

    public void Remove(Guid agentId)
    {
        if (!_activities.TryRemove(agentId, out _))
        {
            return;
        }

        var now = DateTime.UtcNow;

        Updated?.Invoke(
            new AgentActivityDto
            {
                AgentId = agentId,
                State = AgentActivityState.Idle,
                LastSeenUtc = now,
                SinceUtc = now
            }
        );
    }

    public AgentActivityDto? Get(Guid agentId)
    {
        if (!_activities.TryGetValue(agentId, out var activity))
        {
            return null;
        }

        if (DateTime.UtcNow - activity.LastSeenUtc > StaleAfter)
        {
            Remove(agentId);

            return null;
        }

        return activity;
    }
}