using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationStepUpsertDtoValidator : FluentValidatorBase<AutomationStepUpsertDto>
{
    public AutomationStepUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().WithName(L["StepName"]);
        RuleFor(t => t.Description).NotEmpty().When(t => t.ExecutionType is AutomationStepExecutionType.AIAssisted or AutomationStepExecutionType.Escalation or AutomationStepExecutionType.HumanInput or AutomationStepExecutionType.DelegateToAgent).WithName(L["StepDescription"]);
        RuleFor(t => t.Action).NotEmpty().When(t => t.ExecutionType == AutomationStepExecutionType.Direct && !t.LoopEndOrder.HasValue).WithName(L["StepAction"]);
        RuleFor(t => t.Parameters)
            .Must(HasDelegateTarget)
            .When(t => t.ExecutionType == AutomationStepExecutionType.DelegateToAgent)
            .WithMessage(L["Validation:Required", L["DelegateTargetAgent"]])
            .WithName(L["ActionParameters"]);

        RuleFor(t => t.Order).GreaterThan(0).WithName(L["StepOrder"]);
        RuleFor(t => t.TargetAgentId)
            .NotNull()
            .When(t => AutomationStepTargetRules.RequiresTargetAgent(t.ExecutionType, t.LoopEndOrder))
            .WithMessage(L["Validation:Required", L["TargetAgent"]])
            .WithName(L["TargetAgent"]);
        RuleFor(t => t.ExecutionType).IsInEnum().WithName(L["StepExecutionType"]);
        RuleFor(t => t.ForEachItems).MaximumLength(4000).WithName(L["StepForEachItems"]);
        RuleFor(t => t.MaxConcurrency)
            .InclusiveBetween(1, AgentRunLimits.MaxStepConcurrency)
            .When(t => t.MaxConcurrency.HasValue)
            .WithName(L["StepMaxConcurrency"]);
        RuleFor(t => t.MaxConcurrency)
            .Must((step, concurrency) => concurrency == null || !string.IsNullOrWhiteSpace(step.ForEachItems))
            .WithMessage(L["Validation:MaxConcurrencyRequiresForEachItems"])
            .WithName(L["StepMaxConcurrency"]);
        RuleFor(t => t.TimeoutSeconds)
            .InclusiveBetween(1, AgentRunLimits.MaxStepTimeoutSeconds)
            .When(t => t.TimeoutSeconds.HasValue)
            .WithName(L["StepTimeoutSeconds"]);
        RuleFor(t => t.ErrorPolicy).IsInEnum().WithName(L["StepErrorPolicy"]);
        RuleFor(t => t.CompensateStepOrder)
            .Must(order => order is > 0)
            .When(t => t.ErrorPolicy == AutomationStepErrorPolicy.Compensate)
            .WithMessage(L["Validation:Required", L["CompensateStep"]])
            .WithName(L["CompensateStep"]);
        RuleFor(t => t.Condition)
            .MaximumLength(500)
            .WithName(L["Condition"])
            .Must(AutomationConditionExpression.IsValid)
            .When(t => !t.IsConditionAIAssisted && !string.IsNullOrWhiteSpace(t.Condition))
            .WithMessage(L["Validation:InvalidCondition"]);
        RuleFor(t => t.Dependencies).Must((step, dependencies) => dependencies == null || dependencies.All(d => d > 0 && d < step.Order)).WithMessage(L["Validation:InvalidValue"]).WithName(L["Dependencies"]);

        RuleFor(t => t.LoopEndOrder)
            .GreaterThan(t => t.Order)
            .When(t => t.LoopEndOrder.HasValue)
            .WithName(L["StepLoopEndStep"]);
        RuleFor(t => t.MaxIterations)
            .InclusiveBetween(1, AgentRunLimits.MaxLoopIterations)
            .When(t => t.MaxIterations.HasValue)
            .WithName(L["StepMaxIterations"]);
        RuleFor(t => t.MaxIterations)
            .NotNull()
            .When(t => t.LoopEndOrder.HasValue)
            .WithName(L["StepMaxIterations"]);
        RuleFor(t => t.MaxIterations)
            .Null()
            .When(t => !t.LoopEndOrder.HasValue)
            .WithName(L["StepMaxIterations"]);
        RuleFor(t => t.UntilCondition)
            .MaximumLength(500)
            .Must(IsValidConditionTemplate)
            .When(t => !string.IsNullOrWhiteSpace(t.UntilCondition))
            .WithMessage(L["Validation:InvalidCondition"])
            .WithName(L["StepUntilCondition"]);
        RuleFor(t => t.UntilCondition)
            .Empty()
            .When(t => !t.LoopEndOrder.HasValue)
            .WithName(L["StepUntilCondition"]);

        RuleFor(t => t.WaitSeconds)
            .InclusiveBetween(1, AgentRunLimits.MaxStepTimeoutSeconds)
            .When(t => t.WaitSeconds.HasValue)
            .WithName(L["StepWaitSeconds"]);
        RuleFor(t => t.WaitSeconds)
            .Null()
            .When(t => t.ExecutionType != AutomationStepExecutionType.Wait)
            .WithName(L["StepWaitSeconds"]);
        RuleFor(t => t.WaitUntilCondition)
            .MaximumLength(500)
            .Must(IsValidConditionTemplate)
            .When(t => !string.IsNullOrWhiteSpace(t.WaitUntilCondition))
            .WithMessage(L["Validation:InvalidCondition"])
            .WithName(L["StepWaitUntilCondition"]);
        RuleFor(t => t.WaitUntilCondition)
            .Empty()
            .When(t => t.ExecutionType != AutomationStepExecutionType.Wait)
            .WithName(L["StepWaitUntilCondition"]);
        RuleFor(t => t.WaitTimeoutSeconds)
            .InclusiveBetween(1, AgentRunLimits.MaxStepTimeoutSeconds)
            .When(t => t.WaitTimeoutSeconds.HasValue)
            .WithName(L["StepWaitTimeoutSeconds"]);
        RuleFor(t => t.WaitTimeoutSeconds)
            .NotNull()
            .When(t => !string.IsNullOrWhiteSpace(t.WaitUntilCondition))
            .WithName(L["StepWaitTimeoutSeconds"]);
        RuleFor(t => t.WaitTimeoutSeconds)
            .Null()
            .When(t => string.IsNullOrWhiteSpace(t.WaitUntilCondition))
            .WithName(L["StepWaitTimeoutSeconds"]);

        RuleFor(t => t.GoalCondition)
            .MaximumLength(500)
            .Must(IsValidConditionTemplate)
            .When(t => !string.IsNullOrWhiteSpace(t.GoalCondition))
            .WithMessage(L["Validation:InvalidCondition"])
            .WithName(L["StepGoalCondition"]);
        RuleFor(t => t.GoalCondition)
            .Empty()
            .When(t => t.ExecutionType != AutomationStepExecutionType.AIAssisted)
            .WithName(L["StepGoalCondition"]);
        RuleFor(t => t.MaxGoalRounds)
            .InclusiveBetween(1, AgentRunLimits.MaxStepIterations)
            .When(t => t.MaxGoalRounds.HasValue)
            .WithName(L["StepMaxGoalRounds"]);
        RuleFor(t => t.MaxGoalRounds)
            .NotNull()
            .When(t => !string.IsNullOrWhiteSpace(t.GoalCondition))
            .WithName(L["StepMaxGoalRounds"]);
        RuleFor(t => t.MaxGoalRounds)
            .Null()
            .When(t => string.IsNullOrWhiteSpace(t.GoalCondition))
            .WithName(L["StepMaxGoalRounds"]);

        RuleFor(t => t)
            .Custom(
                (step, ruleContext) =>
                {
                    if (step.ExecutionType == AutomationStepExecutionType.Wait
                        && step.WaitSeconds == null
                        && string.IsNullOrWhiteSpace(step.WaitUntilCondition))
                    {
                        ruleContext.AddFailure(nameof(AutomationStepUpsertDto.WaitSeconds), L["Validation:WaitStepRequiresDelayOrCondition"]);
                    }
                }
            );

        RuleFor(t => t.Parameters)
            .Must(x => x.DistinctBy(s => s.Name).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["ActionParameters"]])
            .Must(m => m is not { Count: > 30 })
            .WithMessage(L["Validation:ListCountExceedsLimit", 30])
            .WithName(L["ActionParameters"])
            .ForEach(
                x => x.ChildRules(
                    r =>
                    {
                        r.RuleFor(p => p.Name).NotEmpty().WithName(L["ParameterName"]);
                    }
                )
            );
    }

    private static bool HasDelegateTarget(List<AutomationStepParameterDto> parameters) =>
        parameters.Any(x => x.Name == AutomationStepParameterNames.DelegateTargetAgentId && Guid.TryParse(x.Value, out _));

    // Conditions that contain template expressions are validated after rendering at run time.
    private static bool IsValidConditionTemplate(string? condition) =>
        string.IsNullOrWhiteSpace(condition)
        || condition.Contains("{{", StringComparison.Ordinal)
        || AutomationConditionExpression.IsValid(condition);
}