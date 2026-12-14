using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using OmniAgent.Blazor.Menus;
using Volo.Abp.UI.Navigation;

namespace OmniAgent.Blazor.Components.Layout;

public partial class LoginDisplay : IDisposable
{
    [Inject]
    protected NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    protected IMenuManager MenuManager { get; set; } = null!;

    protected ApplicationMenu? Menu { get; set; }

    protected override async Task OnInitializedAsync()
    {
        Menu = await MenuManager.GetAsync(OmniAgentMenus.Menu.Profile);

        NavigationManager.LocationChanged += OnLocationChanged;
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        InvokeAsync(StateHasChanged);
    }

    private string? GetDisplayUserName() => CurrentUser.UserName;

    public void Dispose()
    {
        NavigationManager.LocationChanged -= OnLocationChanged;
    }
}