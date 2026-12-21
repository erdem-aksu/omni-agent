using System;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AgentRunListRequestDto : PagedListRequestDto
{
    public Guid? AutomationId { get; set; }

    public Guid? AgentId { get; set; }

    public AgentRunStatus? Status { get; set; }
}