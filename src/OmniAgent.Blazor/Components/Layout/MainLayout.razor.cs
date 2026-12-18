using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;
using OmniAgent.Blazor.Services;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace OmniAgent.Blazor.Components.Layout;

public partial class MainLayout : IDisposable
{
    [Inject]
    private NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [Inject]
    private ISettingProvider SettingProvider { get; set; } = null!;

    [Inject]
    private AppStateManager AppStateManager { get; set; } = null!;

    private bool sidebarExpanded = true;
    private bool timeZoneLoaded;

    protected override async Task OnInitializedAsync()
    {
        NavigationManager.LocationChanged += OnLocationChanged;
        AppStateManager.TimeZone = await SettingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);
        timeZoneLoaded = true;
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