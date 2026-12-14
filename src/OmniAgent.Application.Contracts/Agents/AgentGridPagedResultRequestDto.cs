using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AgentGridPagedResultRequestDto : GridPagedResultRequestDto
{
    public bool IncludeAllUsers { get; set; }

    public bool IncludeShared { get; set; }
}