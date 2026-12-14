using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class LibraryAutomationCloneDtoValidator : FluentValidatorBase<LibraryAutomationCloneDto>
{
    public LibraryAutomationCloneDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.LibraryAutomationId).NotEmpty().WithName(L["LibraryAutomationId"]);
        RuleFor(t => t.AgentName).MaximumLength(100).When(t => !string.IsNullOrWhiteSpace(t.AgentName)).WithName(L["AgentName"]);
    }
}