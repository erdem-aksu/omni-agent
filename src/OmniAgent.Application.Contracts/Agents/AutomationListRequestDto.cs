using System;
using OmniAgent.Data;

namespace OmniAgent.Agents;

public class AutomationListRequestDto : PagedListRequestDto
{
    public Guid? TargetAgentId { get; set; }

    public bool? IsActive { get; set; }

    public bool HasExecution { get; set; }

    public bool IncludeAllUsers { get; set; }

    public bool IncludeSystem { get; set; }
}