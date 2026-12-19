using System;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AutomationRunListRequestDto : PagedListRequestDto
{
    public Guid? AutomationId { get; set; }

    public Guid? AgentId { get; set; }

    public AutomationRunStatus? Status { get; set; }
}