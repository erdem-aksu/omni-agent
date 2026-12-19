using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationRunStatus
{
    [Display(Description = $"Enum:{nameof(AutomationRunStatus)}.{nameof(Running)}")]
    Running = 0,

    [Display(Description = $"Enum:{nameof(AutomationRunStatus)}.{nameof(Completed)}")]
    Completed = 1,

    [Display(Description = $"Enum:{nameof(AutomationRunStatus)}.{nameof(Failed)}")]
    Failed = 2,

    [Display(Description = $"Enum:{nameof(AutomationRunStatus)}.{nameof(Cancelled)}")]
    Cancelled = 3,

    [Display(Description = $"Enum:{nameof(AutomationRunStatus)}.{nameof(TimedOut)}")]
    TimedOut = 4,

    [Display(Description = $"Enum:{nameof(AutomationRunStatus)}.{nameof(BudgetExceeded)}")]
    BudgetExceeded = 5
}