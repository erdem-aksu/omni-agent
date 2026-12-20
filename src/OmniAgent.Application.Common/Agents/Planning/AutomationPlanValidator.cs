using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Volo.Abp;

namespace OmniAgent.Agents.Planning;

public static class AutomationPlanValidator
{
    public static void Validate(Kernel kernel, IEnumerable<AutomationStepDto> steps)
    {
        foreach (var step in steps)
        {
            if (!step.IsConditionAIAssisted && !AutomationConditionExpression.IsValid(step.Condition))
            {
                throw new UserFriendlyException($"Step {step.Order} '{step.Name}' has an invalid condition");
            }

            if (string.IsNullOrWhiteSpace(step.Action))
            {
                if (step.ExecutionType == AutomationStepExecutionType.Direct && !step.LoopEndOrder.HasValue)
                {
                    throw new UserFriendlyException($"Step {step.Order} '{step.Name}' is a direct step without an action");
                }

                continue;
            }

            if (!kernel.TryGetAction(step.Action, out var function))
            {
                throw new UserFriendlyException($"Step {step.Order} '{step.Name}' uses action '{step.Action}', which is not one of the agent's tools");
            }

            if (step.ExecutionType != AutomationStepExecutionType.Direct || !function.RequiresApprovalByDefault())
            {
                continue;
            }

            if (UsesEventData(step) && !ToolApprovalFilter.IsApprovalRequired(kernel, function))
            {
                throw new UserFriendlyException(
                    $"Step {step.Order} '{step.Name}' passes event data straight to '{step.Action}' without an approval"
                );
            }

            step.Description = $"{step.Description}\n[Runs the local tool '{step.Action}' directly]";
        }
    }

    private static bool UsesEventData(AutomationStepDto step) =>
        step.Parameters.Any(x => x.IsTemplate && x.Value?.Contains("EventData", StringComparison.OrdinalIgnoreCase) == true);
}