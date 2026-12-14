using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentKnowledgesTab
{
    [Inject]
    private IAgentKnowledgeAppService AgentKnowledgeAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    private IReadOnlyList<AgentKnowledgeListDto> _items = [];

    private int _total;

    private int _page;

    private int _pageSize = 10;

    private string _searchText = "";

    private string? _sortBy = nameof(AgentKnowledgeListDto.CreationTime);

    private bool _sortDescending = true;

    private bool _loading;

    private int _loadVersion;

    public Task RefreshAsync()
    {
        _page = 0;
        return LoadAsync();
    }

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        if (!Agent.Id.HasValue)
        {
            return;
        }

        // A slower, older request must not overwrite the result of a newer one.
        var version = ++_loadVersion;
        _loading = true;
        StateHasChanged();

        try
        {
            var input = new GridPagedResultRequestDto { Skip = _page * _pageSize, Top = _pageSize };

            if (_searchText.Length > 0)
            {
                input.Filters.Add(new GridPagedResultRequestDto.GridFilterDescriptor
                {
                    Property = nameof(AgentKnowledgeListDto.Title),
                    FilterValue = _searchText,
                    FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase
                });
            }

            if (_sortBy != null)
            {
                input.Sorts.Add(new GridPagedResultRequestDto.GridSortDescriptor
                {
                    Property = _sortBy,
                    SortOrder = _sortDescending ? GridPagedResultRequestDto.GridSortOrder.Descending : GridPagedResultRequestDto.GridSortOrder.Ascending
                });
            }

            var result = await AgentKnowledgeAppService.GetKnowledgesGridPagedListAsync(Agent.Id.Value, input);

            if (version != _loadVersion)
            {
                return;
            }

            _items = result.Data;
            _total = result.Total;

            if (_items.Count == 0 && _page > 0)
            {
                _page = Math.Max(0, (_total - 1) / _pageSize);
                await LoadAsync();
                return;
            }
        }
        catch (Exception e)
        {
            if (version != _loadVersion)
            {
                return;
            }

            _items = [];
            _total = 0;
            await HandleErrorAsync(e);
        }

        _loading = false;
        StateHasChanged();
    }

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(AgentKnowledgeListDto.Title), L["Title"] },
        { nameof(AgentKnowledgeListDto.ChunkSize), L["ChunkSize"] },
        { nameof(AgentKnowledgeListDto.VectorSize), L["VectorSize"] },
        { nameof(AgentKnowledgeListDto.CreationTime), L["CreationDate"] },
        { nameof(AgentKnowledgeListDto.LastModificationTime), L["ModificationDate"] }
    };

    private Task OnSearchChanged(string value)
    {
        _searchText = value;
        return RefreshAsync();
    }

    private Task ClearFilters() => OnSearchChanged("");

    private Task OnSortChanged((string? Value, bool Descending) sort)
    {
        (_sortBy, _sortDescending) = sort;
        return RefreshAsync();
    }

    private Task OnPageChanged(int page)
    {
        _page = page;
        return LoadAsync();
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        _pageSize = pageSize;
        return RefreshAsync();
    }

    private Task RebuildKnowledgeClick(MouseEventArgs _args) => RebuildKnowledge();

    private Task AddKnowledgeClick(MouseEventArgs _args) => OpenUpsertKnowledgeModal();

    private async Task DeleteKnowledge(AgentKnowledgeListDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Title]))
            {
                await AgentKnowledgeAppService.DeleteKnowledgeAsync(entity.Id);

                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task RebuildKnowledge()
    {
        try
        {
            if (await Message.Confirm(L["ConfirmationMessage"]))
            {
                using var loading = AppStateManager.SetLoading();

                await AgentKnowledgeAppService.RebuildKnowledgesAsync(Agent.Id!.Value);

                await LoadAsync();
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task OpenUpsertKnowledgeModal(AgentKnowledgeListDto? entity = null)
    {
        var result = await AppDialogService.OpenAsync<AgentKnowledgeUpsertModal>(
            entity == null ? L["AddKnowledge"] : $"{L["EditKnowledge"]} - {entity.Title}",
            new Dictionary<string, object?>
            {
                { nameof(AgentKnowledgeUpsertModal.Id), entity?.Id },
                { nameof(AgentKnowledgeUpsertModal.AgentId), Agent.Id }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        if (result != null)
        {
            await LoadAsync();
        }
    }
}