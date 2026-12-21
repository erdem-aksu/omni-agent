using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AutomationRunHistory
{
    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public Guid AutomationId { get; set; }

    [Parameter]
    public bool CanTrigger { get; set; }

    private PagedListDto<AutomationRunDto> Items { get; set; } = new();

    private AutomationRunListRequestDto Filter { get; } = new() { PageSize = 5 };

    private readonly HashSet<Guid> _expandedRunIds = [];

    private bool _loading = true;

    protected override Task OnInitializedAsync()
    {
        Filter.AutomationId = AutomationId;

        return LoadAsync(0);
    }

    private Task RefreshAsync() => LoadAsync(Filter.PageIndex);

    private async Task LoadAsync(int pageIndex)
    {
        _loading = true;

        try
        {
            Filter.PageIndex = pageIndex;

            Items = await AutomationAppService.GetRunsAsync(Filter);

            if (Items.Items.Count == 0 && Items.TotalCount > 0 && pageIndex > 0)
            {
                await LoadAsync(Items.TotalPages - 1);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            _loading = false;
        }
    }

    private Task OnPageChanged(int page) => LoadAsync(page);

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.PageSize = pageSize;

        return LoadAsync(0);
    }

    private void ToggleDetails(Guid runId)
    {
        if (!_expandedRunIds.Remove(runId))
        {
            _expandedRunIds.Add(runId);
        }
    }

    private static bool IsTerminal(AutomationRunStatus status) =>
        status is AutomationRunStatus.Completed or AutomationRunStatus.Failed or AutomationRunStatus.Cancelled;

    private async Task OpenStepDetailsAsync(AutomationStepRunDto step) =>
        await AppDialogService.OpenAsync<AgentRunTimelineModal>(
            $"{L["RunDetails"]} - {step.Name}",
            new Dictionary<string, object?> { { nameof(AgentRunTimelineModal.RunId), step.AgentRunId } },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Large,
                FullWidth = true
            }
        );

    private async Task RerunAsync(AutomationRunDto run)
    {
        try
        {
            await AutomationAppService.RerunAsync(run.Id);

            await Notify.Success(L["AutomationTriggeredSuccessfully"]);
            await LoadAsync(0);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task ResumeAsync(AutomationRunDto run)
    {
        try
        {
            await AutomationAppService.ResumeAsync(run.Id);

            await Notify.Success(L["ResumeTriggeredSuccessfully"]);
            await LoadAsync(0);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task CancelAsync(AutomationRunDto run)
    {
        try
        {
            await AutomationAppService.CancelRunAsync(run.Id);

            await Notify.Success(L["RunCancelRequested"]);
            await LoadAsync(Filter.PageIndex);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}