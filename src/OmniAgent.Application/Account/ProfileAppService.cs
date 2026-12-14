using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OmniAgent.Emailing;
using OmniAgent.Extensions;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.ObjectMapping;
using Volo.Abp.UI.Navigation.Urls;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace OmniAgent.Account;

[Authorize]
[RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
public class ProfileAppService : IdentityAppServiceBase, IProfileAppService
{
    private readonly IdentityUserManager _userManager;
    private readonly IOptions<IdentityOptions> _identityOptions;
    private readonly IRepository<IdentityUser, Guid> _userRepository;
    private readonly IWorkflowEmailer _workflowEmailer;
    private readonly IAppUrlProvider _appUrlProvider;
    private IObjectMapper AutoObjectMapper { get; }

    public ProfileAppService(
        IdentityUserManager userManager,
        IOptions<IdentityOptions> identityOptions,
        IRepository<IdentityUser, Guid> userRepository,
        IWorkflowEmailer workflowEmailer,
        IAppUrlProvider appUrlProvider,
        IObjectMapper autoObjectMapper)
    {
        _userManager = userManager;
        _identityOptions = identityOptions;
        _userRepository = userRepository;
        _workflowEmailer = workflowEmailer;
        _appUrlProvider = appUrlProvider;
        AutoObjectMapper = autoObjectMapper;
    }

    public async Task<ProfileDto> GetAsync()
    {
        var currentUser = await _userManager.GetByIdAsync(CurrentUser.GetId());

        return AutoObjectMapper.Map<IdentityUser, ProfileDto>(currentUser);
    }

    public async Task<ProfileDto> UpdateAsync(UpdateProfileDto input)
    {
        await _identityOptions.SetAsync();

        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());

        user.SetProperty("DisplayName", input.DisplayName);

        (await _userManager.UpdateAsync(user)).CheckErrors();

        await CurrentUnitOfWork!.SaveChangesAsync();

        return AutoObjectMapper.Map<IdentityUser, ProfileDto>(user);
    }

    public async Task ChangePasswordAsync(ChangePasswordDto input)
    {
        if (input.NewPassword != input.NewPasswordConfirm)
        {
            throw new UserFriendlyException(L["PasswordsDoNotMatch"]);
        }

        await _identityOptions.SetAsync();

        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());

        (await _userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword)).CheckErrors();

        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    public async Task ChangeEmailAsync(ChangeEmailDto input)
    {
        await _identityOptions.SetAsync();

        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());

        if (!await _userManager.CheckPasswordAsync(user, input.CurrentPassword))
        {
            throw new UserFriendlyException(L["InvalidCurrentPassword"]);
        }

        var existingUser = await _userManager.FindByEmailAsync(input.NewEmail);

        if (existingUser != null && existingUser.Id != user.Id)
        {
            throw new UserFriendlyException(L["UserAlreadyExistsWithEmail"]);
        }

        (await _userManager.SetEmailAsync(user, input.NewEmail)).CheckErrors();
        (await _userManager.SetUserNameAsync(user, input.NewEmail)).CheckErrors();
        (await _userManager.UpdateSecurityStampAsync(user)).CheckErrors();

        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var url = (await _appUrlProvider.GetUrlAsync("MVC", "EmailConfirmation"))
            .AddQueryParam(
                new Dictionary<string, object?>
                {
                    { "email", input.NewEmail },
                    { "redirectUrl", await _appUrlProvider.GetUrlAsync("MVC", "Login") },
                    { "token", code }
                }
            );

        await _workflowEmailer.SendEmailConfirmationAsync(user, url);
    }

    public async Task DeleteCloseAccountAsync()
    {
        var currentUser = await _userRepository.GetAsync(CurrentUser.GetId());

        if (!currentUser.IsActive)
        {
            return;
        }

        currentUser.SetIsActive(false);

        await _userRepository.UpdateAsync(currentUser);
    }

    public async Task<TwoFactorStatusDto> GetTwoFactorStatusAsync()
    {
        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());
        var isEnabled = await _userManager.GetTwoFactorEnabledAsync(user);

        return new TwoFactorStatusDto
        {
            IsEnabled = isEnabled,
            RecoveryCodesLeft = isEnabled ? await _userManager.CountRecoveryCodesAsync(user) : 0
        };
    }

    public async Task<TwoFactorSetupDto> BeginTwoFactorSetupAsync()
    {
        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());

        if (await _userManager.GetTwoFactorEnabledAsync(user))
        {
            throw new UserFriendlyException(L["TwoFactorAlreadyEnabled"]);
        }

        (await _userManager.ResetAuthenticatorKeyAsync(user)).CheckErrors();
        var key = (await _userManager.GetAuthenticatorKeyAsync(user))!;

        return new TwoFactorSetupDto
        {
            SharedKey = key,
            AuthenticatorUri = $"otpauth://totp/OmniAgent:{Uri.EscapeDataString(user.Email)}?secret={key}&issuer=OmniAgent&digits=6"
        };
    }

    public async Task<List<string>> EnableTwoFactorAsync(TwoFactorCodeDto input)
    {
        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());

        await VerifyAuthenticatorCodeAsync(user, input.Code);
        (await _userManager.SetTwoFactorEnabledAsync(user, true)).CheckErrors();

        var codes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);

        return codes!.ToList();
    }

    public async Task DisableTwoFactorAsync(TwoFactorCodeDto input)
    {
        var user = await _userManager.GetByIdAsync(CurrentUser.GetId());

        await VerifyAuthenticatorCodeAsync(user, input.Code);
        (await _userManager.SetTwoFactorEnabledAsync(user, false)).CheckErrors();
        (await _userManager.ResetAuthenticatorKeyAsync(user)).CheckErrors();
    }

    private async Task VerifyAuthenticatorCodeAsync(IdentityUser user, string code)
    {
        await _identityOptions.SetAsync();

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new UserFriendlyException(L["InvalidTwoFactorCode"]);
        }

        var isValid = await _userManager.VerifyTwoFactorTokenAsync(
            user,
            _userManager.Options.Tokens.AuthenticatorTokenProvider,
            code.Replace(" ", string.Empty)
        );

        if (isValid)
        {
            return;
        }

        using var uow = UnitOfWorkManager.Begin(requiresNew: true);
        var failedUser = await _userManager.GetByIdAsync(user.Id);
        (await _userManager.AccessFailedAsync(failedUser)).CheckErrors();
        await uow.CompleteAsync();

        throw new UserFriendlyException(L["InvalidTwoFactorCode"]);
    }
}