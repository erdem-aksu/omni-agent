using System;
using System.Collections.Generic;
using OmniAgent.Clock;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AutomationDto : ExtensibleAuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public Guid AgentId { get; set; }

    public string Name { get; set; } = null!;

    public string Description { get; set; } = null!;

    public AutomationType Type { get; set; }

    public AutomationPriority Priority { get; set; } = AutomationPriority.Normal;

    public AutomationStatus Status { get; set; }

    public string? Cron { get; set; }

    public string? TimeZone { get; set; }

    public DateTimeExpression? Interval { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public DateTime? LastExecution { get; set; }

    public DateTime? NextExecution { get; set; }

    public List<AutomationStepDto> Steps { get; set; } = [];

    public StepExecutionMode StepMode { get; set; }

    public bool ContinueOnStepFailure { get; set; }

    public int MaxRetries { get; set; } = 3;

    public int RetryCount { get; set; }

    public TimeSpan? Timeout { get; set; }

    public bool IsActive { get; set; } = true;

    public bool DryRun { get; set; }

    public string? TriggerEventName { get; set; }

    public string? ApiKey { get; set; }

    public string? WatchPath { get; set; }

    public string? WatchFilter { get; set; }

    public bool IncludeSubdirectories { get; set; }
}