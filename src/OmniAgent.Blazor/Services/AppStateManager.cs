using System;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

public class AppStateManager : IScopedDependency
{
    public bool IsLoading { get; private set; }

    public string? TimeZone { get; set; }

    public event EventHandler? LoadingStateChanged;

    public void SetLoading(bool isLoading)
    {
        if (IsLoading == isLoading)
        {
            return;
        }

        IsLoading = isLoading;
        LoadingStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public IDisposable SetLoading()
    {
        IsLoading = true;
        LoadingStateChanged?.Invoke(this, EventArgs.Empty);

        return new DisposeAction(
            () =>
            {
                IsLoading = false;
                LoadingStateChanged?.Invoke(this, EventArgs.Empty);
            }
        );
    }
}