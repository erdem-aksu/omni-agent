using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationRunStartInput
{
    public Automation Automation { get; set; } = null!;

    public AutomationType TriggerType { get; set; }

    public string? TriggerEventName { get; set; }

    public Dictionary<string, string?> TriggerEventData { get; set; } = [];

    public Dictionary<string, string?> TriggerParameters { get; set; } = [];

    public Guid? ParentRunId { get; set; }

    public Guid? AgentTaskId { get; set; }

    public Guid? ChatSessionId { get; set; }

    public RunCapacityPolicy CapacityPolicy { get; set; }

    public string? OrderingKey { get; set; }

    public Guid? RunId { get; set; }

    /// <summary>
    /// When true (the default) the run is committed in its own unit of work before returning, so a
    /// caller that waits for the run can see it from another connection. The scheduler keeps the
    /// run in its claim transaction instead.
    /// </summary>
    public bool CommitImmediately { get; set; } = true;

    /// <summary>
    /// Keeps trigger event values at full length when the event data is the model input itself,
    /// as for chat messages and attachments. Model context limits are enforced separately.
    /// </summary>
    public bool PreserveTriggerEventData { get; set; }

    public List<AutomationStepResumeData> ResumedSteps { get; set; } = [];
}