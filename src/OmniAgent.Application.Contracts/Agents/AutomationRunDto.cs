using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AutomationRunDto
{
    public Guid Id { get; set; }

    public Guid AgentId { get; set; }

    public Guid AutomationId { get; set; }

    public string AutomationName { get; set; } = null!;

    public AutomationType TriggerType { get; set; }

    public string? TriggerEventName { get; set; }

    [DisableAuditing]
    public Dictionary<string, string?> TriggerEventData { get; set; } = [];

    [DisableAuditing]
    public Dictionary<string, string?> TriggerParameters { get; set; } = [];

    public DateTime StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    public AutomationRunStatus Status { get; set; }

    public bool CanResume { get; set; }

    [DisableAuditing]
    public string? ErrorMessage { get; set; }

    public long? TokensUsed { get; set; }

    public int ModelRequestCount { get; set; }

    public int ToolCallCount { get; set; }

    public bool IsDryRun { get; set; }

    public List<AutomationStepRunDto> Steps { get; set; } = [];
}