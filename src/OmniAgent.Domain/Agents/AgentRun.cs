using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

[DisableAuditing]
public class AgentRun : BasicAggregateRoot<Guid>
{
    public Guid AgentId { get; set; }

    public Guid? AutomationId { get; set; }

    public string AutomationName { get; set; } = null!;

    public AutomationType TriggerType { get; set; }

    public string? TriggerEventName { get; set; }

    public Dictionary<string, string?> TriggerEventData { get; set; } = [];

    public Dictionary<string, string?> TriggerParameters { get; set; } = [];

    public DateTime StartTime { get; set; }

    public DateTime? LastHeartbeatAtUtc { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    public AgentRunStatus Status { get; set; }

    public string? ErrorMessage { get; set; }

    public long? TokensUsed { get; set; }

    public int ModelRequestCount { get; set; }

    public int ToolCallCount { get; set; }

    public bool IsDryRun { get; set; }

    public List<AgentStepRun> Steps { get; set; } = [];

    public AgentRun()
    {
    }

    public AgentRun(Guid id) : base(id)
    {
    }
}