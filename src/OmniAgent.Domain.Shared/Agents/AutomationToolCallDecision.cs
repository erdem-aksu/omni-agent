using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationToolCallDecision
{
    [Display(Description = $"Enum:{nameof(AutomationToolCallDecision)}.{nameof(None)}")]
    None = 0,

    [Display(Description = $"Enum:{nameof(AutomationToolCallDecision)}.{nameof(AllowedByPolicy)}")]
    AllowedByPolicy = 1,

    [Display(Description = $"Enum:{nameof(AutomationToolCallDecision)}.{nameof(Approved)}")]
    Approved = 2,

    [Display(Description = $"Enum:{nameof(AutomationToolCallDecision)}.{nameof(DeniedByPolicy)}")]
    DeniedByPolicy = 3,

    [Display(Description = $"Enum:{nameof(AutomationToolCallDecision)}.{nameof(Rejected)}")]
    Rejected = 4,

    [Display(Description = $"Enum:{nameof(AutomationToolCallDecision)}.{nameof(Reused)}")]
    Reused = 5
}