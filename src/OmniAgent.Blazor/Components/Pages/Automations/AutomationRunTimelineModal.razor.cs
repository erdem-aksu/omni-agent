using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AutomationRunTimelineModal
{
    [Inject]
    private IAutomationRunAppService AutomationRunAppService { get; set; } = null!;

    [Parameter]
    public Guid RunId { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private AutomationRunDto? _run;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _run = await AutomationRunAppService.GetAsync(RunId);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            MudDialog.Cancel();
        }
    }

    private static string GetStepDotClass(AutomationStepStatus status) =>
        status switch
        {
            AutomationStepStatus.Completed => "bg-emerald-500",
            AutomationStepStatus.Failed => "bg-red-500",
            AutomationStepStatus.InProgress => "bg-amber-500 animate-pulse",
            _ => "bg-slate-300 dark:bg-white/30"
        };

    private void CloseClick(MouseEventArgs args) => MudDialog.Close();
}