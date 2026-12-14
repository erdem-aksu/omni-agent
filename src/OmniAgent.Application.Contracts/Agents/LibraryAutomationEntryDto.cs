using System.Collections.Generic;
using OmniAgent.Clock;

namespace OmniAgent.Agents;

public class LibraryAutomationEntryDto
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public AutomationType Type { get; set; } = AutomationType.Manual;

    public AutomationPriority Priority { get; set; } = AutomationPriority.Normal;

    public string? Cron { get; set; }

    public DateTimeExpression? Interval { get; set; }

    public StepExecutionMode StepMode { get; set; }

    public bool ContinueOnStepFailure { get; set; }

    public int MaxRetries { get; set; } = 3;

    public string? TriggerEventName { get; set; }

    public List<LibraryAutomationEntryStepDto> Steps { get; set; } = [];
}