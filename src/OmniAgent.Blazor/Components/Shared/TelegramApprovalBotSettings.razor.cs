using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Shared;

public partial class TelegramApprovalBotSettings
{
    [Inject]
    private ITelegramApprovalAppService TelegramApprovalAppService { get; set; } = null!;

    private bool IsConfigured { get; set; }

    private string? Token { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            IsConfigured = await TelegramApprovalAppService.IsBotConfiguredAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private Task SaveTokenClick(MouseEventArgs _args) => SetTokenAsync(Token);

    private Task RemoveClick(MouseEventArgs _args) => SetTokenAsync(null);

    private async Task SetTokenAsync(string? token)
    {
        try
        {
            await TelegramApprovalAppService.SetBotTokenAsync(new TelegramApprovalBotUpdateDto { Token = token });
            IsConfigured = !string.IsNullOrWhiteSpace(token);
            Token = null;

            await Notify.Success(L["SettingsSaved"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}