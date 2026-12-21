using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AgentStepStatus
{
    [Display(Description = $"Enum:{nameof(AgentStepStatus)}.{nameof(Pending)}")]
    Pending = 0,

    [Display(Description = $"Enum:{nameof(AgentStepStatus)}.{nameof(InProgress)}")]
    InProgress = 1,

    [Display(Description = $"Enum:{nameof(AgentStepStatus)}.{nameof(Completed)}")]
    Completed = 2,

    [Display(Description = $"Enum:{nameof(AgentStepStatus)}.{nameof(Failed)}")]
    Failed = 3,

    [Display(Description = $"Enum:{nameof(AgentStepStatus)}.{nameof(Skipped)}")]
    Skipped = 4
}