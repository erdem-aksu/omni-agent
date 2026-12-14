using System;
using System.Threading.Tasks;
using MudBlazor;
using Volo.Abp.AspNetCore.Components.Messages;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

[Dependency(ReplaceServices = true)]
public class MudUiMessageService(ISnackbar snackbar, IDialogService dialogService) : IUiMessageService, IScopedDependency
{
    public Task Info(string message, string? title = null, Action<UiMessageOptions>? options = null)
    {
        Notify(message, title, Severity.Info);
        return Task.CompletedTask;
    }

    public Task Success(string message, string? title = null, Action<UiMessageOptions>? options = null)
    {
        Notify(message, title, Severity.Success);
        return Task.CompletedTask;
    }

    public Task Warn(string message, string? title = null, Action<UiMessageOptions>? options = null)
    {
        Notify(message, title, Severity.Warning);
        return Task.CompletedTask;
    }

    public Task Error(string message, string? title = null, Action<UiMessageOptions>? options = null)
    {
        Notify(message, title, Severity.Error);
        return Task.CompletedTask;
    }

    public async Task<bool> Confirm(string message, string? title = null, Action<UiMessageOptions>? options = null)
    {
        var uiMessageOptions = CreateDefaultUiMessageOptions();
        options?.Invoke(uiMessageOptions);

        var result = await dialogService.ShowMessageBoxAsync(
            title ?? string.Empty,
            message,
            yesText: uiMessageOptions.ConfirmButtonText ?? "OK",
            noText: uiMessageOptions.CancelButtonText);

        return result ?? false;
    }

    private void Notify(string message, string? title, Severity severity)
    {
        var duration = Math.Clamp(message.Length * 40, 3000, 15000);
        var text = string.IsNullOrWhiteSpace(title) ? message : $"{title}: {message}";

        snackbar.Add(text, severity, config =>
        {
            config.ShowCloseIcon = true;
            config.VisibleStateDuration = duration;
        });
    }

    private static UiMessageOptions CreateDefaultUiMessageOptions() => new()
    {
        OkButtonText = "Ok",
        CancelButtonText = "Cancel",
        ConfirmButtonText = "Confirm"
    };
}