using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationManualTriggerEventData
{
    public Guid AgentId { get; set; }

    public Guid AutomationId { get; set; }

    public Dictionary<string, string>? Parameters { get; set; }
}