using System;
using System.Collections.Generic;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AutomationStepRunDto
{
    public Guid Id { get; set; }

    public int Order { get; set; }

    public string Name { get; set; } = null!;

    public AutomationStepStatus Status { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    [DisableAuditing]
    public string? ErrorMessage { get; set; }

    public int RetryCount { get; set; }

    public bool SideEffectCompleted { get; set; }

    [DisableAuditing]
    public string? OutputSummary { get; set; }

    public List<AutomationToolCallDto> ToolCalls { get; set; } = [];
}