using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationStepStatus
{
    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Pending)}")]
    Pending = 0,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Dispatched)}")]
    Dispatched = 1,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Running)}")]
    Running = 2,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Waiting)}")]
    Waiting = 3,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Failed)}")]
    Failed = 4,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Completed)}")]
    Completed = 5,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Cancelled)}")]
    Cancelled = 6,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Skipped)}")]
    Skipped = 7
}