using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace OmniAgent.Blazor.Services;

public class AppDialogService(IDialogService dialogService)
{
    public async Task<object?> OpenAsync<TComponent>(
        string? title = null,
        Dictionary<string, object?>? parameters = null,
        DialogOptions? options = null)
        where TComponent : IComponent
    {
        var dialogParameters = new DialogParameters();
        if (parameters is not null)
        {
            foreach (var (key, value) in parameters)
            {
                dialogParameters.Add(key, value);
            }
        }

        options ??= new DialogOptions { MaxWidth = MaxWidth.Medium, FullWidth = true };

        var reference = await dialogService.ShowAsync<TComponent>(title, dialogParameters, options);
        var result = await reference.Result;

        return result?.Data;
    }

    public async Task<bool> ConfirmAsync(
        string message,
        string? title = null,
        string confirmText = "Confirm",
        string cancelText = "Cancel")
    {
        var result = await dialogService.ShowMessageBoxAsync(
            title ?? string.Empty,
            message,
            yesText: confirmText,
            noText: cancelText
        );

        return result ?? false;
    }
}