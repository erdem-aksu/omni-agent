using OmniAgent.Agents;
using OmniAgent.Data;

namespace OmniAgent.Nodes;

public class NodeStatusRequestDto : PagedListRequestDto
{
    public AgentStatus? Status { get; set; }
}