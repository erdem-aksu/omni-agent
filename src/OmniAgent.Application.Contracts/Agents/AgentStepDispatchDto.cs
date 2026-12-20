using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentStepDispatchDto
{
    public Guid TargetAgentId { get; set; }

    public Guid SourceAgentId { get; set; }

    public Guid AutomationId { get; set; }

    public string AutomationName { get; set; } = null!;

    public AutomationType AutomationType { get; set; } = AutomationType.EventTriggered;

    public Guid RunId { get; set; } = Guid.NewGuid();

    public Guid? ParentRunId { get; set; }

    public AutomationStepDto Step { get; set; } = null!;

    public List<AutomationStepResumeData> PreviousStepResults { get; set; } = [];

    public int? MaxModelRequestsPerStep { get; set; }

    public bool DryRun { get; set; }

    public int TimeoutSeconds { get; set; } = AgentDelegationLimits.DefaultTimeoutSeconds;
}