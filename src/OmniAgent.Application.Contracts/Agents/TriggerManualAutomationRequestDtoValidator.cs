using System.Linq;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class TriggerManualAutomationRequestDtoValidator : FluentValidatorBase<TriggerManualAutomationRequestDto>
{
    public TriggerManualAutomationRequestDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Parameters)
            .Must(p => p.Count <= 50)
            .WithMessage(L["Validation:ListCountExceedsLimit", 50])
            .Must(p => p.Select(x => x.Name).Distinct().Count() == p.Count)
            .WithMessage(L["ManualAutomationParametersUniqueKeys"])
            .WithName(L["Parameters"]);

        RuleForEach(t => t.Parameters)
            .ChildRules(
                param =>
                {
                    param.RuleFor(p => p.Name)
                        .NotEmpty()
                        .MaximumLength(100)
                        .Matches("^[A-Z][a-zA-Z0-9]*$")
                        .WithMessage(L["ManualAutomationParameterKeyInvalid"])
                        .WithName(L["Key"]);

                    param.RuleFor(p => p.Value)
                        .NotEmpty()
                        .MaximumLength(2000)
                        .WithName(L["Value"]);
                }
            );
    }
}