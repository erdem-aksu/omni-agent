using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentStepDispatchDto
{
    public Guid TargetAgentId { get; set; }

    public Guid? OwnerUserId { get; set; }

    public Guid? AutomationId { get; set; }

    public Guid? ChatSessionId { get; set; }

    public RunCapacityPolicy CapacityPolicy { get; set; }

    public string AutomationName { get; set; } = null!;

    public AutomationType AutomationType { get; set; } = AutomationType.EventTriggered;

    public Guid RunId { get; set; } = Guid.NewGuid();

    public Guid? ParentRunId { get; set; }

    public AutomationStepDto Step { get; set; } = null!;

    public AutomationDto Automation { get; set; } = null!;

    public string? TriggerEventName { get; set; }

    public Dictionary<string, string?> TriggerEventData { get; set; } = [];

    public Dictionary<string, string?> TriggerParameters { get; set; } = [];

    public int? LoopStepOrder { get; set; }

    public int? LoopEndOrder { get; set; }

    public int? LoopIterationIndex { get; set; }

    public int? LoopMaxIterations { get; set; }

    public string? LoopUntilCondition { get; set; }

    public List<AutomationLoopIterationData> LoopIterations { get; set; } = [];

    public List<AutomationStepResumeData> PreviousStepResults { get; set; } = [];

    public int? MaxModelRequestsPerStep { get; set; }

    public bool DryRun { get; set; }

    public int TimeoutSeconds { get; set; } = AgentDelegationLimits.DefaultTimeoutSeconds;
}