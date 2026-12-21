using System;
using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class AutomationStepRunDto
{
    public Guid Id { get; set; }

    public int Order { get; set; }

    public string Name { get; set; } = null!;

    public Guid? TargetAgentId { get; set; }

    public string? TargetAgentName { get; set; }

    public Guid AgentRunId { get; set; }

    public AutomationStepStatus Status { get; set; }

    public string? Result { get; set; }

    [DisableAuditing]
    public string? ErrorMessage { get; set; }

    public int AttemptCount { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public TimeSpan? Duration { get; set; }

    public bool IsCompensation { get; set; }
}