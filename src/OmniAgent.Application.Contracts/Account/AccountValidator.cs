using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace OmniAgent.Account;

public class LoginDtoValidator : FluentValidatorBase<LoginDto>
{
    public LoginDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
        RuleFor(t => t.Password).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
    }
}

public class RefreshTokenDtoValidator : FluentValidatorBase<RefreshTokenDto>
{
    public RefreshTokenDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.RefreshToken).NotEmpty().WithName("Token");
    }
}

public class RegisterDtoValidator : FluentValidatorBase<RegisterDto>
{
    public RegisterDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().EmailAddress().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
        RuleFor(t => t.Name).NotEmpty().MaximumLength(IdentityUserConsts.MaxNameLength).WithName(L["DisplayName:Name"]);
        RuleFor(t => t.Password).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
        RuleFor(t => t.MembershipAgreement).Must(x => x).WithMessage(L["Account:MembershipAgreementError"]).WithName(L["DisplayName:MembershipAgreement"]);
    }
}

public class UpdateProfileDtoValidator : FluentValidatorBase<UpdateProfileDto>
{
    public UpdateProfileDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.DisplayName)
            .MaximumLength(64)
            .Matches(@"^[\p{L}\p{N}_\-\s]*$")
            .WithMessage(L["Validation:InvalidCharacters", L["DisplayName"]])
            .WithName(L["DisplayName"])
            .When(dto => !string.IsNullOrEmpty(dto.DisplayName));
    }
}

public class SendEmailConfirmationDtoValidator : FluentValidatorBase<SendEmailConfirmationDto>
{
    public SendEmailConfirmationDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
    }
}

public class ConfirmEmailDtoValidator : FluentValidatorBase<ConfirmEmailDto>
{
    public ConfirmEmailDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
        RuleFor(t => t.Token).NotEmpty().WithName(L["DisplayName:Token"]);
    }
}

public class ResetPasswordDtoValidator : FluentValidatorBase<ResetPasswordDto>
{
    public ResetPasswordDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
        RuleFor(t => t.Token).NotEmpty().WithName(L["DisplayName:Token"]);
        RuleFor(t => t.Password).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
    }
}

public class SendPasswordResetDtoValidator : FluentValidatorBase<SendPasswordResetDto>
{
    public SendPasswordResetDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
    }
}

public class ChangePasswordDtoValidator : FluentValidatorBase<ChangePasswordDto>
{
    public ChangePasswordDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.CurrentPassword).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
        RuleFor(t => t.NewPassword).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).NotEqual(t => t.CurrentPassword).WithMessage(L["NewPasswordSameAsOld"]).WithName(L["DisplayName:NewPassword"]);
        RuleFor(t => t.NewPasswordConfirm).Equal(t => t.NewPassword).WithMessage(L["FieldMustBeMatch", L["DisplayName:NewPassword"]]).When(x => !string.IsNullOrEmpty(x.NewPassword)).WithName(L["DisplayName:NewPasswordConfirm"]);
    }
}

public class CheckEmailDtoValidator : FluentValidatorBase<CheckEmailDto>
{
    public CheckEmailDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().EmailAddress().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
    }
}

public class WebLoginDtoValidator : FluentValidatorBase<WebLoginDto>
{
    public WebLoginDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Email).NotEmpty().MaximumLength(IdentityUserConsts.MaxEmailLength).WithName(L["DisplayName:EmailAddress"]);
        RuleFor(t => t.Password).NotEmpty().MaximumLength(IdentityUserConsts.MaxPasswordLength).WithName(L["DisplayName:Password"]);
    }
}