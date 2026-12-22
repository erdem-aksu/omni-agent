using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using OmniAgent.Clock;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Agents;

public class Automation : FullAuditedAggregateRoot<Guid>
{
    public Guid UserId { get; set; }

    public string Name { get; set; } = null!;

    public string Description { get; set; } = null!;

    public AutomationType Type { get; set; } = AutomationType.Manual;

    public AutomationPriority Priority { get; set; } = AutomationPriority.Normal;

    public AutomationStatus Status { get; set; }

    public string? Cron { get; set; }

    [NotMapped]
    public DateTimeExpression? Interval { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public DateTime? LastExecution { get; set; }

    public DateTime? NextExecution { get; set; }

    [NotMapped]
    public List<AutomationStep> Steps { get; set; } = [];

    public StepExecutionMode StepMode { get; set; }

    public bool ContinueOnStepFailure { get; set; }

    public int MaxRetries { get; set; } = 3;

    public TimeSpan? Timeout { get; set; }

    public long? MaxTokens { get; set; }

    public int? MaxToolCalls { get; set; }

    public int? MaxModelRequestsPerStep { get; set; }

    public int? MaxConsecutiveFailures { get; set; }

    public bool IsActive { get; set; } = true;

    public bool DryRun { get; set; }

    public string? TriggerEventName { get; set; }

    [DisableAuditing]
    public string? ApiKey { get; set; }

    public bool IsSystem { get; set; }

    [NotMapped]
    public bool IsBuiltIn { get; set; }

    public List<Guid> GetTargetAgentIds() =>
        Steps.Where(x => x.TargetAgentId.HasValue).Select(x => x.TargetAgentId!.Value).Distinct().ToList();

    public void ApplyRunStatus(AutomationRunStatus status)
    {
        Status = status switch
        {
            AutomationRunStatus.Completed or AutomationRunStatus.Cancelled
                when Type == AutomationType.Scheduled && IsActive && NextExecution != null => AutomationStatus.Pending,
            AutomationRunStatus.Completed => AutomationStatus.Completed,
            AutomationRunStatus.Failed => AutomationStatus.Failed,
            AutomationRunStatus.Cancelled => AutomationStatus.Cancelled,
            _ => Status
        };
    }

    public Automation()
    {
    }

    public Automation(Guid id) : base(id)
    {
    }
}