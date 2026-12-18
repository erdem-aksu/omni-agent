using OmniAgent.Data;

namespace OmniAgent.Nodes;

public class NodePagedListDto : PagedListDto<NodeListDto>
{
    public int OnlineCount { get; set; }

    public int OfflineCount { get; set; }

    public int DisabledCount { get; set; }

    public NodePagedListDto()
    {
    }

    public NodePagedListDto(PagedListDto<NodeListDto> page)
        : base(page.Items, page.TotalCount, page.PageSize, page.PageIndex)
    {
    }
}