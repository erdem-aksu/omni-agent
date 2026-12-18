using System.Collections.Generic;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AgentGridPagedResultDto : GridPagedResultDto<AgentListDto>
{
    public Dictionary<AgentStatus, int> StatusCounts { get; set; } = new();
}