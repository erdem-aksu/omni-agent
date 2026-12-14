using System;

namespace OmniAgent.Agents;

public class AutomationSaveDto
{
    public Guid AgentId { get; set; }

    public AutomationUpsertDto Automation { get; set; } = new();
}