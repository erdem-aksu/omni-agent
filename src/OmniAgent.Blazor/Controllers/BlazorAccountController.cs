using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OmniAgent.Account;
using OmniAgent.Localization;
using Volo.Abp;
using Volo.Abp.Identity;
using Volo.Abp.Identity.AspNetCore;
using Volo.Abp.Validation;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace OmniAgent.Blazor.Controllers;

[Route("Account/[action]")]
[AutoValidateAntiforgeryToken]
public class BlazorAccountController : OmniAgentController
{
    private readonly AbpSignInManager _signInManager;
    private readonly IAccountAppService _accountAppService;
    private readonly IOptions<IdentityOptions> _identityOptions;
    private readonly IConfiguration _configuration;
    private readonly SsoUserResolver _ssoUserResolver;

    public BlazorAccountController(
        AbpSignInManager signInManager,
        IAccountAppService accountAppService,
        IOptions<IdentityOptions> identityOptions,
        IConfiguration configuration,
        SsoUserResolver ssoUserResolver)
    {
        _signInManager = signInManager;
        _accountAppService = accountAppService;
        _identityOptions = identityOptions;
        _configuration = configuration;
        _ssoUserResolver = ssoUserResolver;

        LocalizationResource = typeof(OmniAgentResource);
    }

    [HttpGet]
    public async Task<IActionResult> Login(string returnUrl)
    {
        if (returnUrl != "/" && !string.IsNullOrEmpty(returnUrl))
        {
            return await RedirectSafelyAsync($"~/login?redirectUrl={Uri.EscapeDataString(returnUrl)}");
        }

        return await RedirectSafelyAsync("~/login");
    }

    [HttpGet]
    public async Task<IActionResult> AccessDenied()
    {
        return await RedirectSafelyAsync("~/unauthorized");
    }

    [HttpPost]
    public async Task<IActionResult> PasswordLogin([FromForm] WebLoginDto loginDto, string redirectUrl)
    {
        try
        {
            ValidateModel();

            if (string.IsNullOrWhiteSpace(loginDto.Email) || string.IsNullOrWhiteSpace(loginDto.Password))
            {
                return await RedirectBackWithAsync("~/login", redirectUrl, error: L["InvalidUserNameOrPassword"]);
            }

            await _identityOptions.SetAsync();

            var user = await _signInManager.UserManager.FindByEmailAsync(loginDto.Email);

            if (user == null)
            {
                return await RedirectBackWithAsync("~/login", redirectUrl, error: L["InvalidUserNameOrPassword"]);
            }

            var signInResult = await _signInManager.PasswordSignInAsync(user, loginDto.Password, loginDto.RememberMe, lockoutOnFailure: true);

            if (signInResult.RequiresTwoFactor)
            {
                return await RedirectBackWithAsync(
                    "~/login/two-factor",
                    redirectUrl,
                    otherParams: new Dictionary<string, string> { { "rememberMe", loginDto.RememberMe.ToString() } }
                );
            }

            if (!signInResult.Succeeded)
            {
                return await RedirectBackWithAsync("~/login", redirectUrl, error: L["InvalidUserNameOrPassword"]);
            }

            return await RedirectToLocalAsync(redirectUrl);
        }
        catch (Exception e)
        {
            return await RedirectBackWithAsync("~/login", redirectUrl, exception: e);
        }
    }

    [HttpGet]
    public async Task<IActionResult> SsoLogin([FromQuery] string? redirectUrl)
    {
        if (!SsoOptions.From(_configuration).IsEnabled)
        {
            return await RedirectBackWithAsync("~/login", redirectUrl);
        }

        var callbackUrl = Url.Action(nameof(SsoCallback), new { redirectUrl });

        return Challenge(_signInManager.ConfigureExternalAuthenticationProperties(SsoOptions.Scheme, callbackUrl), SsoOptions.Scheme);
    }

    [HttpGet]
    public async Task<IActionResult> SsoCallback([FromQuery] string? redirectUrl)
    {
        try
        {
            await _identityOptions.SetAsync();

            var info = await _signInManager.GetExternalLoginInfoAsync();

            if (info == null)
            {
                return await RedirectBackWithAsync("~/login", redirectUrl, error: L["SsoLoginFailed"]);
            }

            var isLinked = await _signInManager.UserManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey) != null
                           || await _ssoUserResolver.TryLinkAsync(info.Principal, info, SsoOptions.From(_configuration));

            var result = isLinked
                ? await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: false)
                : SignInResult.Failed;

            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            if (result.RequiresTwoFactor)
            {
                return await RedirectBackWithAsync("~/login/two-factor", redirectUrl);
            }

            return result.Succeeded
                ? await RedirectToLocalAsync(redirectUrl)
                : await RedirectBackWithAsync("~/login", redirectUrl, error: L["SsoLoginFailed"]);
        }
        catch (Exception e)
        {
            return await RedirectBackWithAsync("~/login", redirectUrl, exception: e);
        }
    }

    [HttpPost]
    public async Task<IActionResult> TwoFactorLogin(
        [FromForm] string? code,
        [FromForm] bool useRecoveryCode,
        [FromQuery] bool rememberMe,
        [FromQuery] string? redirectUrl)
    {
        try
        {
            await _identityOptions.SetAsync();

            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();

            if (user == null)
            {
                return await RedirectBackWithAsync("~/login", redirectUrl);
            }

            var sanitizedCode = code?.Replace(" ", string.Empty) ?? string.Empty;
            var succeeded = false;

            if (!await _signInManager.UserManager.IsLockedOutAsync(user))
            {
                if (useRecoveryCode)
                {
                    succeeded = (await _signInManager.TwoFactorRecoveryCodeSignInAsync(sanitizedCode)).Succeeded;

                    if (!succeeded)
                    {
                        await _signInManager.UserManager.AccessFailedAsync(user);
                    }
                }
                else
                {
                    succeeded = (await _signInManager.TwoFactorAuthenticatorSignInAsync(sanitizedCode, rememberMe, false)).Succeeded;
                }
            }

            return succeeded
                ? await RedirectToLocalAsync(redirectUrl)
                : await RedirectBackWithAsync(
                    "~/login/two-factor",
                    redirectUrl,
                    error: L["InvalidTwoFactorCode"],
                    otherParams: new Dictionary<string, string> { { "rememberMe", rememberMe.ToString() } }
                );
        }
        catch (Exception e)
        {
            return await RedirectBackWithAsync("~/login", redirectUrl, exception: e);
        }
    }

    [HttpPost]
    public async Task<IActionResult> PasswordReset([FromForm] string email, string redirectUrl, [FromForm] string? token = null, [FromForm] string? newPassword = null)
    {
        if (string.IsNullOrEmpty(email))
        {
            return await RedirectBackWithAsync("~/password-reset", redirectUrl, error: L["FieldIsRequired", L["DisplayName:Email"]]);
        }

        if (string.IsNullOrEmpty(token))
        {
            try
            {
                await _accountAppService.SendPasswordResetAsync(
                    new SendPasswordResetDto
                    {
                        Email = email
                    }
                );

                return await RedirectBackWithAsync("~/password-reset", redirectUrl, info: L["PasswordResetMailSentMessage"]);
            }
            catch (Exception e)
            {
                return await RedirectBackWithAsync("~/password-reset", redirectUrl, otherParams: new Dictionary<string, string> { { "email", email } }, exception: e);
            }
        }

        var failedRedirectParams = new Dictionary<string, string>
        {
            { "email", email },
            { "token", token }
        };

        if (string.IsNullOrEmpty(newPassword))
        {
            return await RedirectBackWithAsync("~/password-reset", redirectUrl, error: L["FieldIsRequired", L["DisplayName:NewPassword"]], otherParams: failedRedirectParams);
        }

        try
        {
            await _accountAppService.ResetPasswordAsync(
                new ResetPasswordDto
                {
                    Email = email,
                    Token = token,
                    Password = newPassword
                }
            );

            return await RedirectBackWithAsync("~/password-reset", redirectUrl, info: L["YourPasswordIsSuccessfullyReset"]);
        }
        catch (Exception e)
        {
            return await RedirectBackWithAsync("~/password-reset", redirectUrl, otherParams: failedRedirectParams, exception: e);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Register([FromForm] RegisterDto input, [FromQuery] string redirectUrl)
    {
        try
        {
            await _accountAppService.RegisterAsync(input);

            return await RedirectBackWithAsync("~/login", redirectUrl, info: L["SuccessfullyRegistered"]);
        }
        catch (Exception e)
        {
            return await RedirectBackWithAsync(
                "~/register",
                redirectUrl,
                otherParams: new Dictionary<string, string>
                {
                    { "email", input.Email },
                    { "name", input.Name }
                },
                exception: e
            );
        }
    }

    [HttpGet]
    public async Task<IActionResult> EmailConfirmation(string email, string redirectUrl, string token)
    {
        if (string.IsNullOrEmpty(email))
        {
            return await RedirectBackWithAsync("~/login", redirectUrl, error: L["FieldIsRequired", L["DisplayName:Email"]]);
        }

        if (string.IsNullOrEmpty(token))
        {
            return await RedirectBackWithAsync("~/login", redirectUrl, error: L["FieldIsRequired", L["DisplayName:Token"]]);
        }

        try
        {
            await _accountAppService.ConfirmEmailAsync(
                new ConfirmEmailDto
                {
                    Email = email,
                    Token = token
                }
            );

            return await RedirectBackWithAsync("~/login", redirectUrl, info: L["EmailConfirmationSuccessMessage"]);
        }
        catch (Exception e)
        {
            return await RedirectBackWithAsync("~/login", redirectUrl, exception: e);
        }
    }


    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return Redirect("~/login");
    }

    private async Task<IActionResult> RedirectToLocalAsync(string? redirectUrl)
    {
        if (string.IsNullOrEmpty(redirectUrl) || !Url.IsLocalUrl(redirectUrl) || redirectUrl == "/")
        {
            redirectUrl = "/";
        }

        return await RedirectSafelyAsync($"~/{redirectUrl.RemovePreFix("/")}");
    }

    private async Task<IActionResult> RedirectBackWithAsync(string url, string? redirectUrl, string? error = null, string? info = null, Dictionary<string, string>? otherParams = null, Exception? exception = null)
    {
        var queryParams = new Dictionary<string, string?>
        {
            { "error", error },
            { "info", info },
            { "redirectUrl", redirectUrl }
        };

        if (exception != null)
        {
            queryParams["error"] = exception switch
            {
                AbpIdentityResultException identityResultException => string.Join(", ", identityResultException.IdentityResult.Errors.Select(e => e.Description)),
                AbpValidationException validationException => string.Join(", ", validationException.ValidationErrors.Select(e => e.ErrorMessage)),
                UserFriendlyException userFriendlyException => userFriendlyException.Message,
                _ => L["SystemErrorMessage"]
            };
        }

        if (otherParams != null)
        {
            foreach (var (key, value) in otherParams)
            {
                queryParams.TryAdd(key, value);
            }
        }

        url = QueryHelpers.AddQueryString(url, queryParams);

        return await RedirectSafelyAsync(url);
    }
}