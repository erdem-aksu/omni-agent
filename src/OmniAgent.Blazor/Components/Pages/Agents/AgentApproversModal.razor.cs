using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentApproversModal
{
    [Inject]
    private IApprovalChannelAppService ApprovalChannelAppService { get; set; } = null!;

    [Parameter]
    public Guid AgentId { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private List<ApprovalChannelDto> Channels { get; set; } = [];

    private List<AgentApproverDto> Approvers { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    private bool Saving { get; set; }

    private IEnumerable<string?> HelpTexts =>
        (Approvers.Count == 0 ? Channels.Take(1) : Channels.Where(x => Approvers.Exists(y => y.Channel == x.Name)))
        .Select(x => x.ApproversHelp)
        .Where(x => !string.IsNullOrWhiteSpace(x));

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Channels = await ApprovalChannelAppService.GetListAsync();
            Approvers = await ApprovalChannelAppService.GetApproversAsync(AgentId);
            IsLoading = false;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            MudDialog.Cancel();
        }
    }

    private ApprovalChannelDto? FindChannel(string name) => Channels.Find(x => x.Name == name);

    private void AddClick(MouseEventArgs _args) => Approvers.Add(new AgentApproverDto { Channel = Channels[0].Name });

    private async Task SaveClick(MouseEventArgs _args)
    {
        Saving = true;

        try
        {
            await ApprovalChannelAppService.UpdateApproversAsync(
                new AgentApproversUpdateDto
                {
                    AgentId = AgentId,
                    Approvers = Approvers
                }
            );

            await Message.Success(L["SuccessMessage"]);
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