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
        RuleFor(t => t.Action).NotEmpty().When(t => t.ExecutionType == AutomationStepExecutionType.Direct).WithName(L["StepAction"]);
        RuleFor(t => t.Parameters)
            .Must(HasDelegateTarget)
            .When(t => t.ExecutionType == AutomationStepExecutionType.DelegateToAgent)
            .WithMessage(L["Validation:Required", L["DelegateTargetAgent"]])
            .WithName(L["ActionParameters"]);

        RuleFor(t => t.Order).GreaterThan(0).WithName(L["StepOrder"]);
        RuleFor(t => t.ExecutionType).IsInEnum().WithName(L["StepExecutionType"]);
        RuleFor(t => t.ForEachItems).MaximumLength(4000).WithName(L["StepForEachItems"]);
        RuleFor(t => t.TimeoutSeconds)
            .InclusiveBetween(1, AutomationRunLimits.MaxStepTimeoutSeconds)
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
}