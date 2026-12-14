using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;
using OmniAgent.Account;
using OmniAgent.Settings;
using Volo.Abp.Settings;

namespace OmniAgent.Blazor.Components.Pages;

public partial class Login
{
    [Inject]
    private IAccountAppService AccountAppService { get; set; } = null!;

    private string Email { get; set; } = string.Empty;
    private string Password { get; set; } = string.Empty;
    private bool RememberMe { get; set; }
    private bool IsSelfRegistrationEnabled { get; set; }

    private string? redirectUrl;
    private string? error;
    private string? info;
    private bool errorVisible;
    private bool infoVisible;

    protected override async Task OnInitializedAsync()
    {
        var query = HttpUtility.ParseQueryString(new Uri(NavigationManager.ToAbsoluteUri(NavigationManager.Uri).ToString()).Query);

        error = query.Get("error");
        info = query.Get("info");
        redirectUrl = query.Get("redirectUrl");
        errorVisible = !string.IsNullOrEmpty(error);
        infoVisible = !string.IsNullOrEmpty(info);

        IsSelfRegistrationEnabled = await SettingProvider.IsTrueAsync(OmniAgentSettings.Account.IsSelfRegistrationEnabled);

        await InvokeAsync(StateHasChanged);
    }

    private void Register()
    {
        var queryParameters = new Dictionary<string, string?>();

        if (!redirectUrl.IsNullOrWhiteSpace())
        {
            queryParameters.Add("redirectUrl", redirectUrl);
        }

        NavigationManager.NavigateTo(QueryHelpers.AddQueryString("/register", queryParameters));
    }

    private void SendPasswordResetLink()
    {
        var queryParameters = new Dictionary<string, string?>();

        if (!redirectUrl.IsNullOrWhiteSpace())
        {
            queryParameters.Add("redirectUrl", redirectUrl);
        }

        if (!Email.IsNullOrWhiteSpace())
        {
            queryParameters.Add("email", Email);
        }

        NavigationManager.NavigateTo(QueryHelpers.AddQueryString("/password-reset", queryParameters));
    }

    private async Task SendEmailConfirmationLink()
    {
        if (!await Message.Confirm(L["ResendEmailConfirmationMessage"]))
        {
            return;
        }

        try
        {
            await AccountAppService.SendEmailConfirmationAsync(
                new SendEmailConfirmationDto
                {
                    Email = Email
                }
            );

            await Notify.Info(L["EmailConfirmationSendSuccessMessage"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }
}