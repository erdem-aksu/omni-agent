using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Pages.Automations;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AutomationsTab
{
    [Inject]
    private IAutomationAppService AutomationAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter]
    public EventCallback RefreshRequested { get; set; }

    private string _searchText = "";

    private ListFilter _filter = ListFilter.All;

    private string? _sortBy;

    private bool _sortDescending;

    private int _page;

    private int _pageSize = 10;

    private List<ManagedAutomationSummaryDto> _automations = [];

    protected override async Task OnInitializedAsync() => await LoadAutomationsAsync();

    public async Task RefreshAsync()
    {
        await LoadAutomationsAsync();
        StateHasChanged();
    }

    private async Task LoadAutomationsAsync()
    {
        if (!Agent.Id.HasValue)
        {
            _automations = [];
            return;
        }

        try
        {
            _automations = (await AutomationAppService.GetPagedListAsync(
                new AutomationListRequestDto
                {
                    TargetAgentId = Agent.Id.Value,
                    IncludeSystem = true,
                    PageSize = PagedListRequestDto.MaxPageSize
                }
            )).Items.ToList();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private List<ManagedAutomationSummaryDto> GetFilteredAutomations()
    {
        var query = _automations.Where(
            x => (_filter == ListFilter.All || x.IsActive == (_filter == ListFilter.Active))
                 && (string.IsNullOrEmpty(_searchText) || x.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase))
        );

        Func<ManagedAutomationSummaryDto, object?>? keySelector = _sortBy switch
        {
            nameof(ManagedAutomationSummaryDto.Name) => x => x.Name,
            nameof(ManagedAutomationSummaryDto.Type) => x => x.Type,
            nameof(ManagedAutomationSummaryDto.Status) => x => x.Status,
            nameof(ManagedAutomationSummaryDto.IsActive) => x => x.IsActive,
            _ => null
        };

        if (keySelector != null)
        {
            query = _sortDescending ? query.OrderByDescending(keySelector) : query.OrderBy(keySelector);
        }

        return [.. query];
    }

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(ManagedAutomationSummaryDto.Name), L["AutomationName"] },
        { nameof(ManagedAutomationSummaryDto.Type), L["AutomationType"] },
        { nameof(ManagedAutomationSummaryDto.Status), L["Status"] },
        { nameof(ManagedAutomationSummaryDto.IsActive), L["Active"] }
    };

    private static string GetStatusBadgeClass(AutomationStatus status) => status switch
    {
        AutomationStatus.Pending => "oa-badge-warning",
        AutomationStatus.InProgress => "oa-badge-info",
        AutomationStatus.Completed => "oa-badge-success",
        AutomationStatus.Failed => "oa-badge-danger",
        AutomationStatus.AwaitingPlanApproval => "oa-badge-warning",
        _ => "oa-badge-light"
    };

    private void OnSearchChanged(string value)
    {
        _searchText = value;
        _page = 0;
    }

    private void OnFilterChanged(ListFilter value)
    {
        _filter = value;
        _page = 0;
    }

    private void OnSortChanged((string? Value, bool Descending) sort)
    {
        (_sortBy, _sortDescending) = sort;
        _page = 0;
    }

    private void ClearFilters()
    {
        _searchText = "";
        _filter = ListFilter.All;
        _page = 0;
    }

    private void OnPageSizeChanged(int pageSize)
    {
        _pageSize = pageSize;
        _page = 0;
    }

    private void OpenAutomation(ManagedAutomationSummaryDto dto)
    {
        NavigationManager.NavigateTo($"/automations/{dto.Id}");
    }

    private async Task AddAutomationClick(MouseEventArgs _args)
    {
        if (!Agent.Id.HasValue)
        {
            await Notify.Warn(L["SaveAgentFirst"]);
            return;
        }

        NavigationManager.NavigateTo($"/automations/new?agentId={Agent.Id.Value}");
    }

    private async Task DeleteAutomation(ManagedAutomationSummaryDto dto)
    {
        if (!await Message.Confirm(L["DeleteConfirmationMessage", dto.Name]))
        {
            return;
        }

        try
        {
            await AutomationAppService.DeleteAsync(dto.Id);

            _automations.Remove(dto);
            StateHasChanged();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task ApprovePlanAsync(Guid automationId)
    {
        await AutomationAppService.ApprovePlanAsync(automationId);
        await RefreshRequested.InvokeAsync();
    }

    private async Task TriggerManualAutomationAsync(Guid automationId)
    {
        var automation = _automations.FirstOrDefault(g => g.Id == automationId);
        if (automation == null)
        {
            return;
        }

        var result = await AppDialogService.OpenAsync<TriggerManualAutomationModal>(
            $"{L["TriggerAutomation"]} - {automation.Name}",
            new Dictionary<string, object?>
            {
                { nameof(TriggerManualAutomationModal.AutomationId), automationId },
                { nameof(TriggerManualAutomationModal.AutomationName), automation.Name }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        if (result is true)
        {
            await RefreshRequested.InvokeAsync();
        }
    }
}