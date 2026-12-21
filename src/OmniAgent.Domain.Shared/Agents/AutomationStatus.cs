using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationStatus
{
    [Display(Description = $"Enum:{nameof(AutomationStatus)}.{nameof(Pending)}")]
    Pending = 0,

    [Display(Description = $"Enum:{nameof(AutomationStatus)}.{nameof(InProgress)}")]
    InProgress = 1,

    [Display(Description = $"Enum:{nameof(AutomationStatus)}.{nameof(Completed)}")]
    Completed = 2,

    [Display(Description = $"Enum:{nameof(AutomationStatus)}.{nameof(Failed)}")]
    Failed = 3,

    [Display(Description = $"Enum:{nameof(AutomationStatus)}.{nameof(AwaitingPlanApproval)}")]
    AwaitingPlanApproval = 4,

    [Display(Description = $"Enum:{nameof(AutomationStatus)}.{nameof(Cancelled)}")]
    Cancelled = 5
}