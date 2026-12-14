using System.ComponentModel.DataAnnotations;

namespace OmniAgent.Agents;

public enum StepExecutionMode
{
    [Display(Description = $"Enum:{nameof(StepExecutionMode)}.{nameof(Sequential)}")]
    Sequential = 0,

    [Display(Description = $"Enum:{nameof(StepExecutionMode)}.{nameof(Parallel)}")]
    Parallel = 1
}