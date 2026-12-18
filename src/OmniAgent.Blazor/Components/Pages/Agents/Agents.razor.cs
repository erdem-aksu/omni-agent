using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Pages.Nodes;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using OmniAgent.Settings;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class Agents
{
    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    private AgentGridPagedResultDto Items { get; set; } = new() { Data = [] };

    private bool IsLoading { get; set; } = true;

    private bool CanViewAllAgents { get; set; }
    private bool CanUpgradeAllAgents { get; set; }

    private string? AgentLatestVersion { get; set; }

    private AgentGridPagedResultRequestDto Filter { get; } = new()
    {
        Top = 12,
        Sorts =
        [
            new GridPagedResultRequestDto.GridSortDescriptor
            {
                Property = nameof(AgentListDto.CreationTime),
                SortOrder = GridPagedResultRequestDto.GridSortOrder.Descending
            }
        ]
    };

    private NameValueDto<Guid>? _selectedUser;

    private DateTime? _dateFrom;

    private DateTime? _dateTo;

    private GridPagedResultRequestDto.GridSortDescriptor Sort => Filter.Sorts[0];

    private int PageSize => Filter.Top!.Value;

    private int PageIndex => (Filter.Skip ?? 0) / PageSize;

    private static readonly AgentStatus[] StatusValues = Enum.GetValues<AgentStatus>();

    protected override async Task OnInitializedAsync()
    {
        CanViewAllAgents = await IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        CanUpgradeAllAgents = await IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);

        AgentLatestVersion = await SettingProvider.GetOrNullAsync(OmniAgentSettings.Agent.LatestVersion);

        await LoadAsync(0);
    }

    private async Task LoadAsync(int pageIndex)
    {
        IsLoading = true;

        try
        {
            Filter.Skip = pageIndex * PageSize;

            Items = await AgentAppService.GetGridPagedListAsync(Filter);

            if (Items.Data.Count == 0 && Items.Total > 0 && pageIndex > 0)
            {
                await LoadAsync((Items.Total - 1) / PageSize);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private Task OnSearchChanged(string value)
    {
        Filter.Search = value;
        return LoadAsync(0);
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.Top = pageSize;
        return LoadAsync(0);
    }

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(AgentListDto.CreationTime), L["CreationDate"] },
        { nameof(AgentListDto.LastModificationTime), L["ModificationDate"] },
        { nameof(AgentListDto.Name), L["Name"] }
    };

    private Task SetStatusFilter(AgentStatus? value)
    {
        Filter.Status = value;
        return LoadAsync(0);
    }

    private Task OnUserFilterChanged(NameValueDto<Guid>? value)
    {
        _selectedUser = value;
        Filter.UserId = value?.Value;
        return LoadAsync(0);
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto<Guid>>> LoadUsersAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        try
        {
            var result = await AgentAppService.GetUserSelectListAsync(
                new GridPagedResultRequestDto
                {
                    Skip = request.StartIndex,
                    Top = request.Count,
                    Filters = string.IsNullOrWhiteSpace(request.SearchText)
                        ? []
                        :
                        [
                            new GridPagedResultRequestDto.GridFilterDescriptor
                            {
                                Property = "Name",
                                FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase,
                                FilterValue = request.SearchText
                            }
                        ]
                }
            );

            return new VirtualizedAutocompleteResult<NameValueDto<Guid>>(result.Data, result.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto<Guid>>([], 0);
    }

    private Task OnSortChanged((string? Value, bool Descending) sort)
    {
        Sort.Property = sort.Value ?? nameof(AgentListDto.CreationTime);
        Sort.SortOrder = sort.Descending ? GridPagedResultRequestDto.GridSortOrder.Descending : GridPagedResultRequestDto.GridSortOrder.Ascending;
        return LoadAsync(0);
    }

    private Task OnDateFromChanged(DateTime? value)
    {
        _dateFrom = value;
        Filter.CreationTimeFrom = LocalDateToUtc(value);
        return LoadAsync(0);
    }

    private Task OnDateToChanged(DateTime? value)
    {
        _dateTo = value;
        Filter.CreationTimeTo = LocalDateToUtc(value?.AddDays(1));
        return LoadAsync(0);
    }

    private Task ClearFilters()
    {
        Filter.Search = null;
        Filter.Status = null;
        Filter.UserId = null;
        _dateFrom = null;
        _dateTo = null;
        Filter.CreationTimeFrom = null;
        Filter.CreationTimeTo = null;
        _selectedUser = null;
        Sort.Property = nameof(AgentListDto.CreationTime);
        Sort.SortOrder = GridPagedResultRequestDto.GridSortOrder.Descending;
        return LoadAsync(0);
    }

    private int CountFor(AgentStatus? status) =>
        status == null ? Items.StatusCounts.Values.Sum() : Items.StatusCounts.GetValueOrDefault(status.Value);

    private bool HasFilters =>
        !string.IsNullOrWhiteSpace(Filter.Search)
        || Filter.Status != null
        || Filter.UserId != null
        || Filter.CreationTimeFrom != null
        || Filter.CreationTimeTo != null;

    private async Task DeleteEntityAsync(AgentListDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Name]))
            {
                await AgentAppService.DeleteAsync(entity.Id);

                await LoadAsync(PageIndex);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task RegenerateClientTokenAsync(AgentListDto entity)
    {
        if (!await Message.Confirm(L["RegenerateAgentTokenConfirmation"]))
        {
            return;
        }

        try
        {
            var token = await AgentAppService.RegenerateClientTokenAsync(entity.Id);

            await AppDialogService.OpenAsync<NodeTokenModal>(
                L["AgentClientToken"],
                new Dictionary<string, object?>
                {
                    { nameof(NodeTokenModal.Token), token },
                    { nameof(NodeTokenModal.TokenLabel), L["AgentClientToken"].Value },
                    { nameof(NodeTokenModal.HelpText), L["AgentClientTokenHelp"].Value }
                },
                options: new DialogOptions
                {
                    MaxWidth = MaxWidth.Small,
                    FullWidth = true
                }
            );
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private Task ShareAsync(AgentListDto entity) =>
        AppDialogService.OpenAsync<AgentShareModal>(
            $"{L["ShareAgent"]} - {entity.Name}",
            new Dictionary<string, object?>
            {
                { nameof(AgentShareModal.AgentId), entity.Id }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

    private Task ApproversAsync(AgentListDto entity) =>
        AppDialogService.OpenAsync<AgentApproversModal>(
            $"{L["Approvers"]} - {entity.Name}",
            new Dictionary<string, object?>
            {
                { nameof(AgentApproversModal.AgentId), entity.Id }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

    private async Task UpgradeAllAgentsVersionAsync()
    {
        if (!await Message.Confirm(L["ConfirmationMessage"]))
        {
            return;
        }

        try
        {
            await AgentAppService.UpgradeAllAgentVersionsAsync();

            await LoadAsync(PageIndex);

            await Message.Success(L["SuccessMessage"]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private string GetStatusName(AgentStatus status) => status.GetLocalizedName(L);

    private static string GetStatusDotClass(AgentStatus status) => status switch
    {
        AgentStatus.Running => "bg-emerald-500",
        AgentStatus.Error => "bg-red-500",
        AgentStatus.Creating or AgentStatus.Restarting => "bg-amber-500 animate-pulse",
        AgentStatus.Suspended => "bg-amber-500",
        AgentStatus.Stopped => "bg-slate-500",
        _ => "bg-slate-300 dark:bg-white/20"
    };
}