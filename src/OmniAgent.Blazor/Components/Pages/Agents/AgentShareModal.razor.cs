using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentShareModal
{
    [Inject]
    private IAgentShareAppService AgentShareAppService { get; set; } = null!;

    [Parameter]
    public Guid AgentId { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private List<AgentSharingRoleDto> Roles { get; set; } = [];

    private List<string> BlockingPlugins { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var sharing = await AgentShareAppService.GetAsync(AgentId);
            Roles = sharing.Roles;
            BlockingPlugins = sharing.BlockingPlugins;
            IsLoading = false;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            MudDialog.Cancel();
        }
    }

    private async Task SaveClick(MouseEventArgs _args)
    {
        try
        {
            await AgentShareAppService.UpdateAsync(
                new AgentSharingUpdateDto
                {
                    AgentId = AgentId,
                    RoleIds = Roles.Where(x => x.IsShared).Select(x => x.RoleId).ToList()
                }
            );

            await Message.Success(L["SuccessMessage"]);
            MudDialog.Close(DialogResult.Ok(true));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private void CancelButtonClick(MouseEventArgs _args) => MudDialog.Cancel();
}