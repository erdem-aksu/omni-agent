using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Localization;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Volo.Abp;

namespace OmniAgent.Agents.Planning;

public static class AutomationPlanValidator
{
    public static void Validate(Kernel kernel, IEnumerable<AutomationStepDto> steps, IStringLocalizer localizer)
    {
        foreach (var step in steps)
        {
            if (!step.IsConditionAIAssisted && !AutomationConditionExpression.IsValid(step.Condition))
            {
                throw new UserFriendlyException(localizer["AutomationPlanStepInvalidCondition", step.Order, step.Name]);
            }

            if (string.IsNullOrWhiteSpace(step.Action))
            {
                if (step.ExecutionType == AutomationStepExecutionType.Direct && !step.LoopEndOrder.HasValue)
                {
                    throw new UserFriendlyException(localizer["AutomationPlanStepMissingAction", step.Order, step.Name]);
                }

                continue;
            }

            if (!kernel.TryGetAction(step.Action, out var function))
            {
                throw new UserFriendlyException(localizer["AutomationPlanStepUnknownAction", step.Order, step.Name, step.Action]);
            }

            if (step.ExecutionType != AutomationStepExecutionType.Direct || !function.RequiresApprovalByDefault())
            {
                continue;
            }

            if (UsesEventData(step) && !ToolApprovalFilter.IsApprovalRequired(kernel, function))
            {
                throw new UserFriendlyException(
                    localizer["AutomationPlanStepEventDataWithoutApproval", step.Order, step.Name, step.Action]
                );
            }

            step.Description = $"{step.Description}\n[Runs the local tool '{step.Action}' directly]";
        }
    }

    private static bool UsesEventData(AutomationStepDto step) =>
        step.Parameters.Any(x => x.IsTemplate && x.Value?.Contains("EventData", StringComparison.OrdinalIgnoreCase) == true);
}