using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Identity;

public class UserTokenLimitUpdateDtoValidator : FluentValidatorBase<UserTokenLimitUpdateDto>
{
    public UserTokenLimitUpdateDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Limit).GreaterThanOrEqualTo(0).WithName(L["TokenLimit"]);
    }
}