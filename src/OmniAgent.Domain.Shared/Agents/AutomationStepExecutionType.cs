using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum AutomationStepExecutionType
{
    [Display(Description = $"Enum:{nameof(AutomationStepExecutionType)}.{nameof(Direct)}")]
    Direct = 0,

    [Display(Description = $"Enum:{nameof(AutomationStepExecutionType)}.{nameof(AIAssisted)}")]
    AIAssisted = 1,

    [Display(Description = $"Enum:{nameof(AutomationStepExecutionType)}.{nameof(Escalation)}")]
    Escalation = 2,

    [Display(Description = $"Enum:{nameof(AutomationStepExecutionType)}.{nameof(HumanInput)}")]
    HumanInput = 3,

    [Display(Description = $"Enum:{nameof(AutomationStepExecutionType)}.{nameof(DelegateToAgent)}")]
    DelegateToAgent = 4,

    [Display(Description = $"Enum:{nameof(AutomationStepExecutionType)}.{nameof(Wait)}")]
    Wait = 5
}