using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AgentRunStatus
{
    [Display(Description = $"Enum:{nameof(AgentRunStatus)}.{nameof(Running)}")]
    Running = 0,

    [Display(Description = $"Enum:{nameof(AgentRunStatus)}.{nameof(Completed)}")]
    Completed = 1,

    [Display(Description = $"Enum:{nameof(AgentRunStatus)}.{nameof(Failed)}")]
    Failed = 2,

    [Display(Description = $"Enum:{nameof(AgentRunStatus)}.{nameof(Cancelled)}")]
    Cancelled = 3,

    [Display(Description = $"Enum:{nameof(AgentRunStatus)}.{nameof(TimedOut)}")]
    TimedOut = 4,

    [Display(Description = $"Enum:{nameof(AgentRunStatus)}.{nameof(BudgetExceeded)}")]
    BudgetExceeded = 5
}