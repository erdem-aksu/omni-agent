using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

[DisableAuditing]
public class AutomationRun : BasicAggregateRoot<Guid>
{
    public Guid? AutomationId { get; set; }

    /// <summary>
    /// The key of the built-in template the run was started from; null for runs of a persisted automation.
    /// </summary>
    public string? TemplateKey { get; set; }

    public Guid? ChatSessionId { get; set; }

    public RunCapacityPolicy CapacityPolicy { get; set; }

    /// <summary>
    /// Runs with the same key wait for the earlier ones that target the same agent, so their replies keep their order.
    /// </summary>
    public string? OrderingKey { get; set; }

    public Guid OwnerUserId { get; set; }

    public Guid? ParentRunId { get; set; }

    public Guid? AgentTaskId { get; set; }

    public string AutomationName { get; set; } = null!;

    public AutomationType TriggerType { get; set; }

    public string? TriggerEventName { get; set; }

    public Dictionary<string, string?> TriggerEventData { get; set; } = [];

    public Dictionary<string, string?> TriggerParameters { get; set; } = [];

    public AutomationRunStatus Status { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    public DateTime DeadlineUtc { get; set; }

    public string? ErrorMessage { get; set; }

    public long? TokensUsed { get; set; }

    public int ModelRequestCount { get; set; }

    public int ToolCallCount { get; set; }

    public long? MaxTokens { get; set; }

    public int? MaxToolCalls { get; set; }

    public int? MaxModelRequestsPerStep { get; set; }

    public bool IsDryRun { get; set; }

    /// <summary>
    /// Serialized loop frame while the run is inside a loop, so a restart resumes the same iteration.
    /// </summary>
    public string? LoopState { get; set; }

    public List<AutomationStepRun> Steps { get; set; } = [];

    public AutomationRun()
    {
    }

    public AutomationRun(Guid id) : base(id)
    {
    }

    public bool IsTerminal() => Status is AutomationRunStatus.Failed or AutomationRunStatus.Completed or AutomationRunStatus.Cancelled;
}