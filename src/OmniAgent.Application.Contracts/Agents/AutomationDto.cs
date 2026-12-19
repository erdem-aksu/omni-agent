using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Clock;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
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

    public string? WatchPath { get; set; }

    public string? WatchFilter { get; set; }

    public FileWatchChangeTypes WatchChangeTypes { get; set; } = FileWatchChangeTypes.All;

    public bool IncludeSubdirectories { get; set; }

    public AutomationDto Clone()
    {
        var clone = new AutomationDto
        {
            Id = Id,
            AgentId = AgentId,
            Name = Name,
            Description = Description,
            Type = Type,
            Priority = Priority,
            Status = Status,
            Cron = Cron,
            TimeZone = TimeZone,
            Interval = Interval,
            StartDate = StartDate,
            EndDate = EndDate,
            LastExecution = LastExecution,
            NextExecution = NextExecution,
            Steps = Steps.Select(x => x.Clone()).ToList(),
            StepMode = StepMode,
            ContinueOnStepFailure = ContinueOnStepFailure,
            MaxRetries = MaxRetries,
            Timeout = Timeout,
            MaxTokens = MaxTokens,
            MaxToolCalls = MaxToolCalls,
            MaxModelRequestsPerStep = MaxModelRequestsPerStep,
            MaxConsecutiveFailures = MaxConsecutiveFailures,
            IsActive = IsActive,
            DryRun = DryRun,
            TriggerEventName = TriggerEventName,
            ApiKey = ApiKey,
            WatchPath = WatchPath,
            WatchFilter = WatchFilter,
            WatchChangeTypes = WatchChangeTypes,
            IncludeSubdirectories = IncludeSubdirectories
        };

        foreach (var pair in ExtraProperties)
        {
            clone.ExtraProperties[pair.Key] = pair.Value;
        }

        return clone;
    }
}