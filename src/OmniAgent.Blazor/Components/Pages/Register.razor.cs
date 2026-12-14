using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.WebUtilities;
using OmniAgent.Account;
using OmniAgent.Blazor.Components.Shared;

namespace OmniAgent.Blazor.Components.Pages;

public partial class Register
{
    private readonly EditContext _editContext;

    public Register()
    {
        _editContext = new EditContext(RegisterDto);
    }

    [Inject]
    private IValidator<RegisterDto> RegisterValidator { get; set; } = null!;

    private FluentValidator<RegisterDto> RegisterValidatorRef { get; set; } = null!;

    private string? redirectUrl;
    private string? error;
    private string? info;
    private bool errorVisible;
    private bool infoVisible;

    private RegisterDto RegisterDto { get; set; } = new()
    {
        MembershipAgreement = true,
        ContactPermission = true
    };

    public string? ConfirmNewPassword { get; set; }

    protected override async Task OnInitializedAsync()
    {
        var query = HttpUtility.ParseQueryString(new Uri(NavigationManager.ToAbsoluteUri(NavigationManager.Uri).ToString()).Query);

        error = query.Get("error");
        info = query.Get("info");
        redirectUrl = query.Get("redirectUrl");
        errorVisible = !string.IsNullOrEmpty(error);
        infoVisible = !string.IsNullOrEmpty(info);

        RegisterDto.Email = query.Get("email") ?? RegisterDto.Email;
        RegisterDto.Name = query.Get("name") ?? RegisterDto.Name;

        await InvokeAsync(StateHasChanged);
    }

    private void BackToLogin()
    {
        var queryParameters = new Dictionary<string, string?>();

        if (!redirectUrl.IsNullOrWhiteSpace())
        {
            queryParameters.Add("redirectUrl", redirectUrl);
        }

        NavigationManager.NavigateTo(QueryHelpers.AddQueryString("/login", queryParameters));
    }
}