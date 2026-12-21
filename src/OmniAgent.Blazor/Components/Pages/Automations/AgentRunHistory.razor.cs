using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public partial class AgentRunHistory
{
    [Inject]
    private IAgentRunAppService AgentRunAppService { get; set; } = null!;

    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public Guid AutomationId { get; set; }

    [Parameter, EditorRequired]
    public Guid AgentId { get; set; }

    [Parameter]
    public bool CanTrigger { get; set; }

    private PagedListDto<AgentRunDto> Items { get; set; } = new();

    private AgentRunListRequestDto Filter { get; } = new() { PageSize = 5 };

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

            Items = await AgentRunAppService.GetPagedListAsync(Filter);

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

    private async Task OpenDetailsAsync(AgentRunDto run) =>
        await AppDialogService.OpenAsync<AgentRunTimelineModal>(
            $"{L["RunDetails"]} - {FormatDateTime(run.StartTime, "G")}",
            new Dictionary<string, object?> { { nameof(AgentRunTimelineModal.RunId), run.Id } },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Large,
                FullWidth = true
            }
        );

    private async Task RerunAsync(AgentRunDto run)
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

    private async Task ResumeAsync(AgentRunDto run)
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

    private async Task CancelAsync(AgentRunDto run)
    {
        try
        {
            await AgentRunAppService.CancelAsync(run.Id);

            await Notify.Success(L["RunCancelRequested"]);
            await LoadAsync(Filter.PageIndex);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task EmergencyStopAsync()
    {
        if (!await Message.Confirm(L["EmergencyStopConfirm"]))
        {
            return;
        }

        try
        {
            await AgentRunAppService.CancelAllAsync(AgentId);

            await Notify.Success(L["EmergencyStopRequested"]);
            await LoadAsync(Filter.PageIndex);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}