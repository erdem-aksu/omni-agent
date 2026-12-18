using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AutomationAgentSelectRequestDto : GridPagedResultRequestDto
{
    public bool IncludeAllUsers { get; set; }

    public bool IncludeSystem { get; set; }
}