using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AgentRunTimelineModal
{
    [Inject]
    private IAgentRunAppService AgentRunAppService { get; set; } = null!;

    [Parameter]
    public Guid RunId { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private AgentRunDto? _run;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _run = await AgentRunAppService.GetAsync(RunId);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            MudDialog.Cancel();
        }
    }

    private static string GetStepDotClass(AgentStepStatus status) =>
        status switch
        {
            AgentStepStatus.Completed => "bg-emerald-500",
            AgentStepStatus.Failed => "bg-red-500",
            AgentStepStatus.InProgress => "bg-amber-500 animate-pulse",
            _ => "bg-slate-300 dark:bg-white/30"
        };

    private void CloseClick(MouseEventArgs args) => MudDialog.Close();
}