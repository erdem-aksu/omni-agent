using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AgentStatus
{
    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Draft)}")]
    Draft = 0,

    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Creating)}")]
    Creating = 1,

    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Running)}")]
    Running = 2,

    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Stopped)}")]
    Stopped = 3,

    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Error)}")]
    Error = 4,

    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Suspended)}")]
    Suspended = 5,

    [Display(Description = $"Enum:{nameof(AgentStatus)}.{nameof(Restarting)}")]
    Restarting = 6
}