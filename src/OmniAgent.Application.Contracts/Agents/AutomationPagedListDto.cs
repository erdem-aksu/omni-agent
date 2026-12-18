using System.Collections.Generic;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AutomationPagedListDto : PagedListDto<ManagedAutomationSummaryDto>
{
    public int ActiveCount { get; set; }

    public int PausedCount { get; set; }

    public AutomationPagedListDto()
    {
    }

    public AutomationPagedListDto(IReadOnlyList<ManagedAutomationSummaryDto> items, int totalCount, int pageSize, int pageIndex)
        : base(items, totalCount, pageSize, pageIndex)
    {
    }
}