using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Library;

public partial class CreateAutomationFromLibraryModal
{
    [Inject]
    private ILibraryAutomationPublicAppService LibraryAutomationAppService { get; set; } = null!;

    [Parameter]
    public Guid LibraryAutomationId { get; set; }

    [Parameter]
    public string LibraryAutomationName { get; set; } = "";

    private LibraryAutomationCloneDto EditingEntity { get; set; } = new();

    private bool Saving { get; set; }

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override void OnInitialized()
    {
        EditingEntity.AgentName = LibraryAutomationName;
        _editContext = new EditContext(EditingEntity);
    }

    private async Task FormSubmit()
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            EditingEntity.LibraryAutomationId = LibraryAutomationId;

            var result = await LibraryAutomationAppService.CloneToAgentAsync(EditingEntity);

            MudDialog.Close(DialogResult.Ok<object?>(result));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }
}