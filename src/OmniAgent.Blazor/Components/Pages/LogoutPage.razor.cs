using System.Threading.Tasks;

namespace OmniAgent.Blazor.Components.Pages;

public partial class LogoutPage
{
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        NavigationManager.NavigateTo("/Account/Logout", true);
    }
}