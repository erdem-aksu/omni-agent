using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using OmniAgent.Emailing;
using OmniAgent.Extensions;
using OmniAgent.Settings;
using Volo.Abp;
using Volo.Abp.Caching;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Settings;
using Volo.Abp.UI.Navigation.Urls;
using Volo.Abp.Users;

namespace OmniAgent.Account;

[RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
public class AccountAppService : OmniAgentAppService, IAccountAppService
{
    private readonly IdentityUserManager _userManager;
    private readonly IdentitySecurityLogManager _identitySecurityLogManager;
    private readonly IOptions<IdentityOptions> _identityOptions;
    private readonly IdentityDynamicClaimsPrincipalContributorCache _identityDynamicClaimsPrincipalContributorCache;
    private readonly IAbpClaimsPrincipalFactory _abpClaimsPrincipalFactory;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IWorkflowEmailer _workflowEmailer;
    private readonly IAppUrlProvider _appUrlProvider;
    private readonly IDistributedCache<EmailRateLimitCacheItem> _rateLimitCache;

    public AccountAppService(
        IdentityUserManager userManager,
        IdentitySecurityLogManager identitySecurityLogManager,
        IOptions<IdentityOptions> identityOptions,
        IdentityDynamicClaimsPrincipalContributorCache ıdentityDynamicClaimsPrincipalContributorCache,
        IAbpClaimsPrincipalFactory abpClaimsPrincipalFactory,
        ICurrentPrincipalAccessor principalAccessor,
        IWorkflowEmailer workflowEmailer,
        IAppUrlProvider appUrlProvider,
        IDistributedCache<EmailRateLimitCacheItem> rateLimitCache)
    {
        _userManager = userManager;
        _identitySecurityLogManager = identitySecurityLogManager;
        _identityOptions = identityOptions;
        _identityDynamicClaimsPrincipalContributorCache = ıdentityDynamicClaimsPrincipalContributorCache;
        _abpClaimsPrincipalFactory = abpClaimsPrincipalFactory;
        _principalAccessor = principalAccessor;
        _workflowEmailer = workflowEmailer;
        _appUrlProvider = appUrlProvider;
        _rateLimitCache = rateLimitCache;
    }

    public async Task RegisterAsync(RegisterDto input)
    {
        await CheckSelfRegistrationAsync();

        await _identityOptions.SetAsync();

        var user = await _userManager.FindByEmailAsync(input.Email);

        if (user != null && (await _userManager.IsEmailConfirmedAsync(user) || user.IsExternal))
        {
            throw new UserFriendlyException(L["UserAlreadyExistsWithEmail"]);
        }

        var isNewUser = user == null;
        user ??= new IdentityUser(GuidGenerator.Create(), input.Email, input.Email, CurrentTenant.Id);

        user.Name = input.Name;

        if (isNewUser)
        {
            (await _userManager.CreateAsync(user, input.Password)).CheckErrors();
            (await _userManager.AddDefaultRolesAsync(user)).CheckErrors();
        }
        else
        {
            if (await _userManager.HasPasswordAsync(user))
            {
                await _userManager.RemovePasswordAsync(user);
            }

            (await _userManager.AddPasswordAsync(user, input.Password)).CheckErrors();
            (await _userManager.SetEmailAsync(user, input.Email)).CheckErrors();

            await CheckEmailRateLimitAsync(input.Email);
        }

        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var url = (await _appUrlProvider.GetUrlAsync("MVC", "EmailConfirmation"))
            .AddQueryParam(
                new Dictionary<string, object?>
                {
                    { "email", input.Email },
                    { "redirectUrl", await _appUrlProvider.GetUrlAsync("MVC", "Login") },
                    { "token", code }
                }
            );

        await _workflowEmailer.SendEmailConfirmationAsync(user, url);
    }

    public async Task CheckEmail(CheckEmailDto input)
    {
        var user = await _userManager.FindByEmailAsync(input.Email);

        if (user != null && (user.EmailConfirmed || user.IsExternal))
        {
            throw new UserFriendlyException(L["UserAlreadyExistsWithEmail"]);
        }
    }

    public async Task SendEmailConfirmationAsync(SendEmailConfirmationDto input)
    {
        var user = await _userManager.FindByEmailAsync(input.Email);

        if (user == null || await _userManager.IsEmailConfirmedAsync(user))
        {
            return;
        }

        await CheckEmailRateLimitAsync(input.Email);

        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var url = (await _appUrlProvider.GetUrlAsync("MVC", "EmailConfirmation"))
            .AddQueryParam(
                new Dictionary<string, object?>
                {
                    { "email", input.Email },
                    { "redirectUrl", await _appUrlProvider.GetUrlAsync("MVC", "Login") },
                    { "token", code }
                }
            );

        await _workflowEmailer.SendEmailConfirmationAsync(user, url);
    }

    public async Task ConfirmEmailAsync(ConfirmEmailDto input)
    {
        var user = await _userManager.FindByEmailAsync(input.Email);

        if (user == null || await _userManager.IsEmailConfirmedAsync(user))
        {
            throw new AbpIdentityResultException(IdentityResult.Failed(_userManager.ErrorDescriber.InvalidToken()));
        }

        (await _userManager.ConfirmEmailAsync(user, input.Token)).CheckErrors();
        (await _userManager.UpdateSecurityStampAsync(user)).CheckErrors();
    }

    public async Task SendPasswordResetAsync(SendPasswordResetDto input)
    {
        var user = await _userManager.FindByEmailAsync(input.Email);

        if (user == null)
        {
            return;
        }

        await CheckEmailRateLimitAsync(input.Email);

        var code = await _userManager.GeneratePasswordResetTokenAsync(user);
        var url = (await _appUrlProvider.GetUrlAsync("MVC", "PasswordReset"))
            .AddQueryParam(
                new Dictionary<string, object?>
                {
                    { "email", input.Email },
                    { "redirectUrl", await _appUrlProvider.GetUrlAsync("MVC", "Login") },
                    { "token", code }
                }
            );

        await _workflowEmailer.SendPasswordResetAsync(user, url);
    }

    public async Task ResetPasswordAsync(ResetPasswordDto input)
    {
        await _identityOptions.SetAsync();

        var user = await _userManager.FindByEmailAsync(input.Email);

        if (user == null)
        {
            throw new AbpIdentityResultException(IdentityResult.Failed(_userManager.ErrorDescriber.InvalidToken()));
        }

        (await _userManager.ResetPasswordAsync(user, input.Token, input.Password)).CheckErrors();

        await _identitySecurityLogManager.SaveAsync(
            new IdentitySecurityLogContext
            {
                Identity = IdentitySecurityLogIdentityConsts.Identity,
                Action = IdentitySecurityLogActionConsts.ChangePassword
            }
        );
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteServiceName)]
    public async Task DynamicClaimsRefreshAsync()
    {
        await _identityDynamicClaimsPrincipalContributorCache.ClearAsync(CurrentUser.GetId(), CurrentUser.TenantId);
        await _abpClaimsPrincipalFactory.CreateDynamicAsync(_principalAccessor.Principal);
    }

    private async Task CheckSelfRegistrationAsync()
    {
        if (!await SettingProvider.IsTrueAsync(OmniAgentSettings.Account.IsSelfRegistrationEnabled))
        {
            throw new UserFriendlyException(L["SelfRegistrationDisabledMessage"]);
        }
    }

    private async Task CheckEmailRateLimitAsync(string email)
    {
        var normalizedEmail = _userManager.NormalizeEmail(email);

        var cacheItem = await _rateLimitCache.GetAsync(normalizedEmail);

        if (cacheItem is { SendCount: >= 3 })
        {
            throw new UserFriendlyException(L["EmailRateLimitExceeded"]);
        }

        cacheItem ??= new EmailRateLimitCacheItem
        {
            CreationTime = DateTime.UtcNow,
            SendCount = 0
        };

        cacheItem.SendCount++;

        await _rateLimitCache.SetAsync(
            normalizedEmail,
            cacheItem,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpiration = cacheItem.CreationTime.AddMinutes(30)
            }
        );
    }
}