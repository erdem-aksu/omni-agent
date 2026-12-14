using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.AgentAuditLogs;

public partial class AgentAuditLogList
{
    [Inject]
    private IAgentLogAppService AgentLogAppService { get; set; } = null!;

    private MudDataGrid<AgentAuditLogDto> Grid { get; set; } = null!;

    private List<AgentAuditLogAgentDto> AgentOptions { get; set; } = [];

    private string? _search;

    private Guid? _agentFilter;

    private DateRange? _dateRange;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            AgentOptions = await AgentLogAppService.GetAuditLogAgentsAsync();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private Task RefreshClick(MouseEventArgs _args) => Grid.ReloadServerData();

    private Task OnSearchChanged(string value)
    {
        _search = value;

        return ResetAndReloadAsync();
    }

    private bool HasFilters =>
        !string.IsNullOrEmpty(_search) || _agentFilter.HasValue || _dateRange?.Start != null || _dateRange?.End != null;

    private Task ClearFiltersAsync()
    {
        _search = null;
        _agentFilter = null;
        _dateRange = null;

        return ResetAndReloadAsync();
    }

    private Task OnAgentFilterChanged(Guid? value)
    {
        _agentFilter = value;

        return ResetAndReloadAsync();
    }

    private Task OnDateRangeChanged(DateRange? value)
    {
        _dateRange = value;

        return ResetAndReloadAsync();
    }

    private Task ResetAndReloadAsync()
    {
        if (Grid.CurrentPage == 0)
        {
            return Grid.ReloadServerData();
        }

        // Changing the page reloads the server data by itself.
        Grid.NavigateTo(Page.First);

        return Task.CompletedTask;
    }

    private async Task<GridData<AgentAuditLogDto>> ServerReload(GridState<AgentAuditLogDto> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        try
        {
            var result = await AgentLogAppService.GetAuditLogsPagedListAsync(
                new AgentAuditLogRequestDto
                {
                    Skip = state.Page * state.PageSize,
                    Top = state.PageSize,
                    AgentId = _agentFilter,
                    Text = _search,
                    StartTime = ToUtc(_dateRange?.Start),
                    EndTime = ToUtc(_dateRange?.End?.AddDays(1))
                }
            );

            return new GridData<AgentAuditLogDto> { Items = result.Data, TotalItems = result.Total };
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            return new GridData<AgentAuditLogDto> { Items = [], TotalItems = 0 };
        }
    }

    private static DateTime? ToUtc(DateTime? localDate) =>
        localDate.HasValue ? DateTime.SpecifyKind(localDate.Value.Date, DateTimeKind.Local).ToUniversalTime() : null;
}