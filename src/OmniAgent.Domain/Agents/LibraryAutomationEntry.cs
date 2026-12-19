using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using OmniAgent.Clock;

namespace OmniAgent.Agents;

public class LibraryAutomationEntry
{
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public AutomationType Type { get; set; } = AutomationType.Manual;

    public AutomationPriority Priority { get; set; } = AutomationPriority.Normal;

    public string? Cron { get; set; }

    [NotMapped]
    public DateTimeExpression? Interval { get; set; }

    public StepExecutionMode StepMode { get; set; }

    public bool ContinueOnStepFailure { get; set; }

    public int MaxRetries { get; set; } = 3;

    public string? TriggerEventName { get; set; }

    public string? WatchPath { get; set; }

    public string? WatchFilter { get; set; }

    public FileWatchChangeTypes WatchChangeTypes { get; set; } = FileWatchChangeTypes.All;

    public bool IncludeSubdirectories { get; set; }

    [NotMapped]
    public List<LibraryAutomationEntryStep> Steps { get; set; } = [];
}