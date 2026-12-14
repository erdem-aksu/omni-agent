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
    }
}