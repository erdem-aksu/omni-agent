using System;
using System.Threading.Tasks;
using System.Web;

namespace OmniAgent.Blazor.Components.Pages;

public partial class PasswordReset
{
    private string? PasswordResetEmail { get; set; }

    private string? PasswordResetToken { get; set; }

    private string? NewPassword { get; set; }

    private string? ConfirmNewPassword { get; set; }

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

        PasswordResetEmail = query.Get("email");
        PasswordResetToken = query.Get("token");

        await InvokeAsync(StateHasChanged);
    }
}