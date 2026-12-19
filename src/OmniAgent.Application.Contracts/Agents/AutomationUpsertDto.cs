using System;
using System.Collections.Generic;
using OmniAgent.Clock;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class AutomationUpsertDto : EntityDto<Guid?>, IHasConcurrencyStamp
{
    public string ConcurrencyStamp { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public AutomationType Type { get; set; }

    public AutomationPriority Priority { get; set; }

    public AutomationStatus Status { get; set; }

    public string? Cron { get; set; }

    public DateTimeExpression? Interval { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public List<AutomationStepUpsertDto> Steps { get; set; } = [];

    public StepExecutionMode StepMode { get; set; }

    public bool ContinueOnStepFailure { get; set; }

    public int MaxRetries { get; set; }

    public TimeSpan? Timeout { get; set; }

    public long? MaxTokens { get; set; }

    public int? MaxToolCalls { get; set; }

    public int? MaxModelRequestsPerStep { get; set; }

    public int? MaxConsecutiveFailures { get; set; }

    public bool IsActive { get; set; }

    public bool DryRun { get; set; }

    public string? TriggerEventName { get; set; }

    [DisableAuditing]
    public string? ApiKey { get; set; }

    public string? WatchPath { get; set; }

    public string? WatchFilter { get; set; }

    public FileWatchChangeTypes WatchChangeTypes { get; set; } = FileWatchChangeTypes.All;

    public bool IncludeSubdirectories { get; set; }
}