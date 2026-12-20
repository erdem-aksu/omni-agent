using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationStepErrorPolicy
{
    [Display(Description = $"Enum:{nameof(AutomationStepErrorPolicy)}.{nameof(Stop)}")]
    Stop = 0,

    [Display(Description = $"Enum:{nameof(AutomationStepErrorPolicy)}.{nameof(Continue)}")]
    Continue = 1,

    [Display(Description = $"Enum:{nameof(AutomationStepErrorPolicy)}.{nameof(Compensate)}")]
    Compensate = 2
}