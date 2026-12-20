using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationDelegationResult
{
    public bool Success { get; set; }

    public bool TimedOut { get; set; }

    public bool Cancelled { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public Guid TargetAgentId { get; set; }

    public string? TargetAgentName { get; set; }

    public List<AutomationDelegationRun> Runs { get; set; } = [];
}