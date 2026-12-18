using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Shared;

public partial class ApprovalChannelSettings
{
    [Inject]
    private IApprovalChannelAppService ApprovalChannelAppService { get; set; } = null!;

    private List<ApprovalChannelSettingsDto> Channels { get; set; } = [];

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        try
        {
            Channels = await ApprovalChannelAppService.GetSettingsListAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task SaveAsync(ApprovalChannelSettingsDto channel)
    {
        try
        {
            await ApprovalChannelAppService.UpdateSettingsAsync(
                new ApprovalChannelSettingsUpdateDto
                {
                    Channel = channel.Name,
                    Values = channel.Settings.ToDictionary(x => x.Name, x => x.Value)
                }
            );

            await LoadAsync();

            await Notify.Success(L["SettingsSaved"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task RemoveAsync(ApprovalChannelSettingsDto channel)
    {
        try
        {
            await ApprovalChannelAppService.DeleteSettingsAsync(channel.Name);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}