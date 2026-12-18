using OmniAgent.Data;

namespace OmniAgent.Nodes;

public class NodeListRequestDto : PagedListRequestDto
{
    public NodeKind? Kind { get; set; }

    public string? Tag { get; set; }

    public NodeStatusFilter Status { get; set; }
}