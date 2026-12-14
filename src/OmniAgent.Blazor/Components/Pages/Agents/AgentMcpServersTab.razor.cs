using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Shared;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentMcpServersTab
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    private string _searchText = "";

    private ListFilter _filter = ListFilter.All;

    private string? _sortBy;

    private bool _sortDescending;

    private int _page;

    private int _pageSize = 10;

    private Dictionary<Guid, McpServerStatusDto> _statuses = new();

    [Inject]
    private IAgentMcpAppService AgentMcpAppService { get; set; } = null!;

    protected override Task OnInitializedAsync() => LoadStatusesAsync();

    private async Task LoadStatusesAsync()
    {
        if (Agent.Id is not { } agentId || agentId == Guid.Empty)
        {
            return;
        }

        try
        {
            _statuses = (await AgentMcpAppService.GetTestStatusesAsync(agentId)).ToDictionary(x => x.McpServerId);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private McpServerStatusDto? GetStatus(AgentMcpServerUpsertDto server) =>
        server.Id.HasValue
        && _statuses.TryGetValue(server.Id.Value, out var status)
        && status.Endpoint == server.Endpoint
        && status.TransportType == server.TransportType
            ? status
            : null;

    // A command line or a query string can carry credentials, so the list shows neither.
    private static string? GetDisplayEndpoint(AgentMcpServerUpsertDto server)
    {
        if (server.TransportType == AgentMcpTransportType.Stdio)
        {
            return server.Endpoint.Split(' ', 2)[0];
        }

        return Uri.TryCreate(server.Endpoint, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Path) : null;
    }

    public Task RefreshAsync()
    {
        StateHasChanged();
        return Task.CompletedTask;
    }

    private List<AgentMcpServerUpsertDto> GetFilteredServers()
    {
        var query = Agent.McpServers.Where(
            x => (_filter == ListFilter.All || x.IsActive == (_filter == ListFilter.Active))
                 && (string.IsNullOrEmpty(_searchText)
                     || x.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase)
                     || GetDisplayEndpoint(x)?.Contains(_searchText, StringComparison.OrdinalIgnoreCase) == true)
        );

        Func<AgentMcpServerUpsertDto, object?>? keySelector = _sortBy switch
        {
            nameof(AgentMcpServerUpsertDto.Name) => x => x.Name,
            nameof(AgentMcpServerUpsertDto.Endpoint) => GetDisplayEndpoint,
            nameof(AgentMcpServerUpsertDto.IsActive) => x => x.IsActive,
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
        { nameof(AgentMcpServerUpsertDto.Name), L["McpServerName"] },
        { nameof(AgentMcpServerUpsertDto.Endpoint), L["McpServerEndpoint"] },
        { nameof(AgentMcpServerUpsertDto.IsActive), L["Active"] }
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

    private Task AddMcpServerClick(MouseEventArgs _args) => OpenUpsertMcpServerModal();

    private async Task OpenUpsertMcpServerModal(AgentMcpServerUpsertDto? dto = null)
    {
        var dtoToEdit = dto != null
            ? ObjectMapper.Map<AgentMcpServerUpsertDto, AgentMcpServerUpsertDto>(dto)
            : new AgentMcpServerUpsertDto();

        var result = await AppDialogService.OpenAsync<AgentMcpServerUpsertModal>(
            dto == null ? L["AddMcpServer"] : $"{L["EditMcpServer"]} - {dto.Name}",
            new Dictionary<string, object?>
            {
                { nameof(AgentMcpServerUpsertModal.EditingEntity), dtoToEdit },
                { nameof(AgentMcpServerUpsertModal.AgentId), Agent.Id }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        // A test is recorded even when the dialog is cancelled.
        await LoadStatusesAsync();
        StateHasChanged();

        if (result is AgentMcpServerUpsertDto updatedDto)
        {
            if (dto == null)
            {
                Agent.McpServers.Add(updatedDto);
            }
            else
            {
                ObjectMapper.Map(updatedDto, dto);
            }

            StateHasChanged();
        }
    }

    private async Task DeleteMcpServer(AgentMcpServerUpsertDto dto)
    {
        if (await Message.Confirm(L["DeleteConfirmationMessage", dto.Name]))
        {
            Agent.McpServers.Remove(dto);

            StateHasChanged();
        }
    }
}