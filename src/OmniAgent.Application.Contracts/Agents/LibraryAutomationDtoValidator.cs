using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class LibraryAutomationDtoValidator : FluentValidatorBase<LibraryAutomationDto>
{
    public LibraryAutomationDtoValidator(IAbpLazyServiceProvider lazyServiceProvider)
        : base(lazyServiceProvider)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName(L["Name"]);
        RuleFor(x => x.Description).MaximumLength(500).WithName(L["Description"]);
        RuleFor(x => x.LongDescription).MaximumLength(5000).WithName(L["LongDescription"]);
        RuleForEach(x => x.Automations)
            .ChildRules(
                automation =>
                {
                    automation.RuleForEach(a => a.Steps)
                        .ChildRules(
                            step =>
                            {
                                step.RuleFor(s => s.Condition)
                                    .MaximumLength(500)
                                    .Must(AutomationConditionExpression.IsValid)
                                    .When(s => !s.IsConditionAIAssisted && !string.IsNullOrWhiteSpace(s.Condition))
                                    .WithMessage(L["Validation:InvalidCondition"])
                                    .WithName(L["Condition"]);
                            }
                        );
                }
            );
    }
}