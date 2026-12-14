using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationPriority
{
    [Display(Description = $"Enum:{nameof(AutomationPriority)}.{nameof(Low)}")]
    Low = 0,

    [Display(Description = $"Enum:{nameof(AutomationPriority)}.{nameof(Normal)}")]
    Normal = 1,

    [Display(Description = $"Enum:{nameof(AutomationPriority)}.{nameof(High)}")]
    High = 2,

    [Display(Description = $"Enum:{nameof(AutomationPriority)}.{nameof(Critical)}")]
    Critical = 3
}