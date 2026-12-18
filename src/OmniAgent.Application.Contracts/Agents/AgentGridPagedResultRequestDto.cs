using System;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AgentGridPagedResultRequestDto : GridPagedResultRequestDto
{
    public string? Search { get; set; }

    public AgentStatus? Status { get; set; }

    public Guid? UserId { get; set; }

    public DateTime? CreationTimeFrom { get; set; }

    public DateTime? CreationTimeTo { get; set; }
}