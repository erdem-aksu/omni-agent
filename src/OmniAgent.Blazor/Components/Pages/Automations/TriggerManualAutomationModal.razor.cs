using System;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class TriggerManualAutomationModal
{
    [Inject]
    private IValidator<TriggerManualAutomationRequestDto> Validator { get; set; } = null!;

    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Parameter]
    public Guid AutomationId { get; set; }

    [Parameter]
    public string AutomationName { get; set; } = string.Empty;

    private TriggerManualAutomationRequestDto EditingEntity { get; set; } = new();

    private FluentValidator<TriggerManualAutomationRequestDto> ValidatorRef { get; set; } = null!;

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override void OnInitialized()
    {
        EditingEntity.AutomationId = AutomationId;
        EditingEntity.Parameters = [];
        _editContext = new EditContext(EditingEntity);
    }

    private void AddParameter()
    {
        EditingEntity.Parameters.Add(new NameValueDto("", ""));
    }

    private void RemoveParameter(NameValueDto parameter)
    {
        EditingEntity.Parameters.Remove(parameter);
    }

    private async Task FormSubmit()
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        try
        {
            await AutomationAppService.TriggerManualAutomationAsync(EditingEntity);

            await Notify.Success(L["AutomationTriggeredSuccessfully"]);
            MudDialog.Close(DialogResult.Ok<object?>(true));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private void AddParameterClick(MouseEventArgs _args) => AddParameter();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }
}