using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;

namespace OmniAgent.Blazor.Components.Pages.Nodes;

public partial class NodeTokenModal
{
    [Parameter]
    public string Token { get; set; } = null!;

    [Parameter]
    public string? TokenLabel { get; set; }

    [Parameter]
    public string? HelpText { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private void CloseButtonClick(MouseEventArgs _args) => MudDialog.Close(DialogResult.Ok(true));
}