using System;
using System.Threading.Tasks;
using MudBlazor;
using Volo.Abp.AspNetCore.Components.Notifications;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

[Dependency(ReplaceServices = true)]
public class MudUiNotificationService(ISnackbar snackbar) : IUiNotificationService, IScopedDependency
{
    public Task Info(string message, string? title = null, Action<UiNotificationOptions>? options = null)
    {
        Notify(message, title, Severity.Info);
        return Task.CompletedTask;
    }

    public Task Success(string message, string? title = null, Action<UiNotificationOptions>? options = null)
    {
        Notify(message, title, Severity.Success);
        return Task.CompletedTask;
    }

    public Task Warn(string message, string? title = null, Action<UiNotificationOptions>? options = null)
    {
        Notify(message, title, Severity.Warning);
        return Task.CompletedTask;
    }

    public Task Error(string message, string? title = null, Action<UiNotificationOptions>? options = null)
    {
        Notify(message, title, Severity.Error);
        return Task.CompletedTask;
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
}