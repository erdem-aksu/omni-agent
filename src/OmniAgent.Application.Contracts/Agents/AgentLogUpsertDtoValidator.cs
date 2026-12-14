using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentLogUpsertDtoValidator : FluentValidatorBase<AgentLogUpsertDto>
{
    public AgentLogUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.AgentId).NotEmpty().WithName(L["Agent"]);
        RuleFor(t => t.Message).NotEmpty().WithName(L["Message"]);
    }
}