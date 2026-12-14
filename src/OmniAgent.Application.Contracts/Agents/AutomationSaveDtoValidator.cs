using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationSaveDtoValidator : FluentValidatorBase<AutomationSaveDto>
{
    public AutomationSaveDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.AgentId).NotEmpty();
        RuleFor(t => t.Automation).SetValidator(new AutomationUpsertDtoValidator(LazyServiceProvider));
    }
}