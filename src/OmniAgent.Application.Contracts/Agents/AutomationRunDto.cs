using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AutomationRunDto
{
    public Guid Id { get; set; }

    public Guid? AutomationId { get; set; }

    public string AutomationName { get; set; } = null!;

    public Guid? ParentRunId { get; set; }

    public AutomationType TriggerType { get; set; }

    public string? TriggerEventName { get; set; }

    public AutomationRunStatus Status { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    [DisableAuditing]
    public string? ErrorMessage { get; set; }

    public long? TokensUsed { get; set; }

    public int ModelRequestCount { get; set; }

    public int ToolCallCount { get; set; }

    public bool IsDryRun { get; set; }

    public bool CanResume { get; set; }

    public List<AutomationStepRunDto> Steps { get; set; } = [];
}