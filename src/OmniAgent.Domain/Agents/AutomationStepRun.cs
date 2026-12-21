using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

[DisableAuditing]
public class AutomationStepRun : Entity<Guid>
{
    public Guid AutomationRunId { get; set; }

    public int Order { get; set; }

    public string Name { get; set; } = null!;

    public Guid? TargetAgentId { get; set; }

    public string? TargetAgentName { get; set; }

    public Guid AgentRunId { get; set; }

    public AutomationStepStatus Status { get; set; }

    public AutomationStep Step { get; set; } = null!;

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public int AttemptCount { get; set; }

    public DateTime? NextAttemptTime { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    public int? TimeoutSeconds { get; set; }

    public bool IsCompensation { get; set; }

    public bool SideEffectCompleted { get; set; }

    public AutomationStepRun()
    {
    }

    public AutomationStepRun(Guid id) : base(id)
    {
    }
}