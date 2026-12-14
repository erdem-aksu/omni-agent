using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;

namespace OmniAgent.Blazor.Components.Layout;

public partial class MainLayout : IDisposable
{
    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    private bool sidebarExpanded = true;

    protected override void OnInitialized()
    {
        NavigationManager.LocationChanged += OnLocationChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            sidebarExpanded = await IsWideScreenAsync();
            StateHasChanged();
        }
    }

    private async Task<bool> IsWideScreenAsync()
    {
        try
        {
            return await JSRuntime.InvokeAsync<int>("eval", "window.innerWidth") >= 1024;
        }
        catch
        {
            // ignore
            return true;
        }
    }

    public void Dispose()
    {
        NavigationManager.LocationChanged -= OnLocationChanged;
    }

    private void SidebarToggleClick()
    {
        sidebarExpanded = !sidebarExpanded;
    }

    private async void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        sidebarExpanded = await IsWideScreenAsync();

        StateHasChanged();
    }
}