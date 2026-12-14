using System;
using System.Collections.Generic;
using System.Globalization;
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
    private ITelegramApprovalAppService TelegramApprovalAppService { get; set; } = null!;

    [Parameter]
    public Guid AgentId { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private List<ApproverRow> Approvers { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Approvers = (await TelegramApprovalAppService.GetApproversAsync(AgentId))
                .Select(
                    x => new ApproverRow
                    {
                        UserId = x.TelegramUserId.ToString(CultureInfo.InvariantCulture),
                        ChatId = x.TelegramChatId.ToString(CultureInfo.InvariantCulture)
                    }
                )
                .ToList();
            IsLoading = false;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            MudDialog.Cancel();
        }
    }

    private void AddClick(MouseEventArgs _args) => Approvers.Add(new ApproverRow());

    private async Task SaveClick(MouseEventArgs _args)
    {
        try
        {
            // Unparsable input becomes zero, which the service rejects.
            await TelegramApprovalAppService.UpdateApproversAsync(
                new AgentApproversUpdateDto
                {
                    AgentId = AgentId,
                    Approvers = Approvers
                        .Select(x => new AgentApproverDto { TelegramUserId = Parse(x.UserId), TelegramChatId = Parse(x.ChatId) })
                        .ToList()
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

    private static long Parse(string? value) =>
        long.TryParse(value?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) ? id : 0;

    private sealed class ApproverRow
    {
        public string? UserId { get; set; }

        public string? ChatId { get; set; }
    }
}