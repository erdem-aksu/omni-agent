using System;

namespace OmniAgent.Agents;

public class AutomationListRequestDto
{
    public Guid? AgentId { get; set; }

    public bool IncludeAllUsers { get; set; }

    public bool IncludeSystem { get; set; }

    public bool IncludeShared { get; set; }
}