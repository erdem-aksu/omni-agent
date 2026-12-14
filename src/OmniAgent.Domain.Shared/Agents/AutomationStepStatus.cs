using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationStepStatus
{
    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Pending)}")]
    Pending = 0,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(InProgress)}")]
    InProgress = 1,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Completed)}")]
    Completed = 2,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Failed)}")]
    Failed = 3,

    [Display(Description = $"Enum:{nameof(AutomationStepStatus)}.{nameof(Skipped)}")]
    Skipped = 4
}