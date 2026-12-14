using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace OmniAgent.Blazor.Components.Pages;

public partial class ChatRenameDialog
{
    [Parameter]
    public string? Title { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private void CancelClick() => MudDialog.Cancel();

    private void SaveClick() => MudDialog.Close(Title?.Trim());
}