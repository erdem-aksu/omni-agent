using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using OmniAgent.Blazor.Menus;
using Volo.Abp.UI.Navigation;

namespace OmniAgent.Blazor.Components.Layout;

public partial class NavMenu
{
    [Inject]
    private IMenuManager MenuManager { get; set; } = null!;

    private ApplicationMenu? Menu { get; set; }

    [Parameter]
    public string MenuName { get; set; } = OmniAgentMenus.Menu.Main;

    protected override async Task OnInitializedAsync()
    {
        Menu = await MenuManager.GetAsync(MenuName);
    }
}