using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentApproversUpdateDto
{
    public Guid AgentId { get; set; }

    public List<AgentApproverDto> Approvers { get; set; } = [];
}