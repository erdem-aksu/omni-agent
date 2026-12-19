using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AutomationRerunEventData
{
    public Guid AgentId { get; set; }

    public Guid AutomationId { get; set; }

    public string? TriggerEventName { get; set; }

    public Dictionary<string, string?> EventData { get; set; } = [];

    public Dictionary<string, string?> Parameters { get; set; } = [];
}