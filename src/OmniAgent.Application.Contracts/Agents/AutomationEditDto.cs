using System;

namespace OmniAgent.Agents;

public class AutomationEditDto
{
    public Guid AgentId { get; set; }

    public string AgentName { get; set; } = null!;

    public bool IsSystem { get; set; }

    public AutomationUpsertDto Automation { get; set; } = new();
}