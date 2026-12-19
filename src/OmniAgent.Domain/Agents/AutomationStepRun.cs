using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

[DisableAuditing]
public class AutomationStepRun : Entity<Guid>
{
    public Guid AutomationRunId { get; set; }

    public int Order { get; set; }

    public string Name { get; set; } = null!;

    public AutomationStepStatus Status { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    public string? ErrorMessage { get; set; }

    public int RetryCount { get; set; }

    public bool SideEffectCompleted { get; set; }

    public string? OutputSummary { get; set; }

    public List<AutomationToolCall> ToolCalls { get; set; } = [];

    public AutomationStepRun()
    {
    }

    public AutomationStepRun(Guid id) : base(id)
    {
    }
}