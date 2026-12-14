using System;

namespace OmniAgent.Agents;

public class ManagedAutomationSummaryDto
{
    public Guid Id { get; set; }

    public Guid AgentId { get; set; }

    public string? AgentName { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public AutomationType Type { get; set; }

    public bool IsActive { get; set; }

    public bool IsSystem { get; set; }

    public AutomationStatus Status { get; set; }

    public string? Cron { get; set; }

    public string? TriggerEventName { get; set; }

    public int StepCount { get; set; }

    public DateTime? LastExecution { get; set; }

    public DateTime? NextExecution { get; set; }

    public bool IsShared { get; set; }
}