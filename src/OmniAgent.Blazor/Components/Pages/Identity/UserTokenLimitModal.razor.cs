using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Identity;

namespace OmniAgent.Blazor.Components.Pages.Identity;

public partial class UserTokenLimitModal
{
    [Inject]
    private IIdentityUserAppService UserAppService { get; set; } = null!;

    [Parameter]
    public Guid Id { get; set; }

    private UserTokenLimitDto? Entity { get; set; }

    private long EffectiveLimit => Entity?.Limit ?? Entity?.DefaultLimit ?? 0;

    private bool Saving { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            Entity = await UserAppService.GetTokenLimitAsync(Id);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);

            MudDialog.Cancel();
        }
    }

    private async Task SaveClick(MouseEventArgs _args)
    {
        Saving = true;

        try
        {
            await UserAppService.UpdateTokenLimitAsync(Id, new UserTokenLimitUpdateDto { Limit = Entity!.Limit });

            MudDialog.Close(DialogResult.Ok(true));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private void CancelButtonClick(MouseEventArgs _args) => MudDialog.Cancel();
}