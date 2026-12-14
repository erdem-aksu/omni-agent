using System.Collections.Generic;
using OmniAgent.Validation;
using FluentValidation;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace OmniAgent.Identity;

public class IdentityUserCreateOrUpdateDtoValidator : FluentValidatorBase<IdentityUserCreateOrUpdateDtoBase>
{
    public IdentityUserCreateOrUpdateDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.UserName).NotEmpty().MaximumLength(IdentityUserConsts.MaxUserNameLength).When(t => t.RoleNames.IsNullOrEmpty(), ApplyConditionTo.CurrentValidator).WithName(L["DisplayName:UserName"]);
        RuleFor(t => t.Name).MaximumLength(IdentityUserConsts.MaxNameLength).WithName(L["DisplayName:Name"]);
        RuleFor(t => t.Surname).MaximumLength(IdentityUserConsts.MaxSurnameLength).WithName(L["DisplayName:Surname"]);
        RuleFor(t => t.Email).NotEmpty().When(t => !t.RoleNames.IsNullOrEmpty(), ApplyConditionTo.CurrentValidator).MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
    }
}

public class IdentityUserDtoValidator : FluentValidatorBase<IdentityUserCreateDto>
{
    public IdentityUserDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        Include(new IdentityUserCreateOrUpdateDtoValidator(lazyServiceProvider));

        RuleFor(t => t.Password).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
    }
}

public class IdentityUserUpdateDtoValidator : FluentValidatorBase<IdentityUserUpdateDto>
{
    public IdentityUserUpdateDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        Include(new IdentityUserCreateOrUpdateDtoValidator(lazyServiceProvider));

        RuleFor(t => t.Password).MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
    }
}

public class IdentityRoleCreateOrUpdateDtoValidator : FluentValidatorBase<IdentityRoleCreateOrUpdateDtoBase>
{
    public IdentityRoleCreateOrUpdateDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().MaximumLength(IdentityRoleConsts.MaxNameLength).WithName(L["DisplayName:RoleName"]);
    }
}

public class IdentityRoleDtoValidator : FluentValidatorBase<IdentityRoleCreateDto>
{
    public IdentityRoleDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        Include(new IdentityRoleCreateOrUpdateDtoValidator(lazyServiceProvider));
    }
}

public class IdentityRoleUpdateDtoValidator : FluentValidatorBase<IdentityRoleUpdateDto>
{
    public IdentityRoleUpdateDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        Include(new IdentityRoleCreateOrUpdateDtoValidator(lazyServiceProvider));
    }
}