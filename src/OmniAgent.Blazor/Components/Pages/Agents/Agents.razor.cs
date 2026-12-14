using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Pages.Nodes;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using OmniAgent.Settings;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class Agents
{
    [Inject]
    private IAgentAppService AgentAppService { get; set; } = null!;

    private List<AgentListDto> Items { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    private bool CanViewAllAgents { get; set; }
    private bool CanUpgradeAllAgents { get; set; }

    private string? AgentLatestVersion { get; set; }

    private string? _search;

    private AgentStatus? _statusFilter;

    private Guid? _userFilter;

    private DateTime? _dateFrom;

    private DateTime? _dateTo;

    private string _sortBy = nameof(AgentListDto.CreationTime);

    private bool _sortDescending = true;

    private int _page = 1;

    private const string AgentListPath = "/agents";

    private int _pageSize = 24;

    private const int PageChunkSize = 1000;

    private static readonly AgentStatus[] StatusValues = Enum.GetValues<AgentStatus>();

    private List<(Guid Id, string Label)> UserOptions => Items
        .Where(x => x.CreatorId.HasValue)
        .GroupBy(x => x.CreatorId!.Value)
        .Select(g => (Id: g.Key, Label: GetUserLabel(g.First())))
        .OrderBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    private List<AgentListDto> Filtered
    {
        get
        {
            var filtered = Items
                .Where(x => _statusFilter == null || x.Status == _statusFilter)
                .Where(x => _userFilter == null || x.CreatorId == _userFilter)
                .Where(x => _dateFrom == null || x.CreationTime >= _dateFrom.Value)
                .Where(x => _dateTo == null || x.CreationTime < _dateTo.Value.AddDays(1))
                .Where(
                    x => string.IsNullOrWhiteSpace(_search)
                         || ContainsText(x.Name, _search)
                         || (CanViewAllAgents
                             && (ContainsText(x.UserName, _search) || ContainsText(x.UserEmail, _search) || ContainsText(x.ServerName, _search)))
                );

            Func<AgentListDto, object?> keySelector = _sortBy switch
            {
                nameof(AgentListDto.Name) => x => x.Name,
                nameof(AgentListDto.LastModificationTime) => x => x.LastModificationTime,
                _ => x => x.CreationTime
            };

            var comparer = _sortBy == nameof(AgentListDto.Name)
                ? Comparer<object?>.Create((x, y) => StringComparer.CurrentCultureIgnoreCase.Compare(x as string, y as string))
                : Comparer<object?>.Default;

            return _sortDescending
                ? filtered.OrderByDescending(keySelector, comparer).ToList()
                : filtered.OrderBy(keySelector, comparer).ToList();
        }
    }

    private int PageCount => Math.Max(1, (int)Math.Ceiling(Filtered.Count / (double)_pageSize));

    private List<AgentListDto> PagedItems => Filtered.Skip((_page - 1) * _pageSize).Take(_pageSize).ToList();

    protected override async Task OnInitializedAsync()
    {
        CanViewAllAgents = await IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        CanUpgradeAllAgents = await IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);

        AgentLatestVersion = await SettingProvider.GetOrNullAsync(OmniAgentSettings.Agent.LatestVersion);

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            // The server clamps each page to 1000 rows, so fetch every
            // page and keep the full list for client-side filtering.
            var loaded = new List<AgentListDto>();
            var skip = 0;

            while (true)
            {
                var result = await AgentAppService.GetGridPagedListAsync(
                    new AgentGridPagedResultRequestDto
                    {
                        IncludeAllUsers = CanViewAllAgents,
                        IncludeShared = true,
                        Skip = skip,
                        Top = PageChunkSize,
                        Sorts =
                        [
                            new GridPagedResultRequestDto.GridSortDescriptor
                            {
                                Property = nameof(AgentListDto.CreationTime),
                                SortOrder = GridPagedResultRequestDto.GridSortOrder.Descending
                            }
                        ]
                    }
                );

                loaded.AddRange(result.Data);
                skip += result.Data.Count;

                if (result.Data.Count == 0 || skip >= result.Total)
                {
                    break;
                }
            }

            Items = loaded;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            _page = Math.Clamp(_page, 1, PageCount);
            IsLoading = false;
        }
    }

    private void OnSearchChanged(string value)
    {
        _search = value;
        _page = 1;
    }

    private void OnPageSizeChanged(int pageSize)
    {
        _pageSize = pageSize;
        _page = 1;
    }

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(AgentListDto.CreationTime), L["CreationDate"] },
        { nameof(AgentListDto.LastModificationTime), L["ModificationDate"] },
        { nameof(AgentListDto.Name), L["Name"] }
    };

    private void SetStatusFilter(AgentStatus? value)
    {
        _statusFilter = value;
        _page = 1;
    }

    private void OnPageChanged(int page) => _page = Math.Clamp(page, 1, PageCount);

    private void OnUserFilterChanged(Guid? value)
    {
        _userFilter = value;
        _page = 1;
    }

    private void OnSortChanged((string? Value, bool Descending) sort)
    {
        _sortBy = sort.Value ?? nameof(AgentListDto.CreationTime);
        _sortDescending = sort.Descending;
        _page = 1;
    }

    private void OnDateFromChanged(DateTime? value)
    {
        _dateFrom = value;
        _page = 1;
    }

    private void OnDateToChanged(DateTime? value)
    {
        _dateTo = value;
        _page = 1;
    }

    private static string GetUserLabel(AgentListDto dto) =>
        !string.IsNullOrWhiteSpace(dto.UserName)
            ? dto.UserName
            : !string.IsNullOrWhiteSpace(dto.UserEmail)
                ? dto.UserEmail
                : dto.CreatorId?.ToString() ?? string.Empty;

    private void ClearFilters()
    {
        _search = null;
        _statusFilter = null;
        _userFilter = null;
        _dateFrom = null;
        _dateTo = null;
        _sortBy = nameof(AgentListDto.CreationTime);
        _sortDescending = true;
        _page = 1;
    }

    private int CountFor(AgentStatus? status) =>
        status == null ? Items.Count : Items.Count(x => x.Status == status);

    private async Task DeleteEntityAsync(AgentListDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Name]))
            {
                await AgentAppService.DeleteAsync(entity.Id);

                await LoadAsync();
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
            $"{L["TelegramApprovers"]} - {entity.Name}",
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

    private Task UpgradeAllAgentsVersionClick(MouseEventArgs _args) => UpgradeAllAgentsVersionAsync();

    private Task NewAgentClick(MouseEventArgs _args) => OpenUpsertAsync();

    private Task OpenUpsertAsync(AgentListDto? entity = null)
    {
        NavigationManager.NavigateTo($"{AgentListPath}/{entity?.Id.ToString() ?? "new"}");

        return Task.CompletedTask;
    }

    private async Task UpgradeAllAgentsVersionAsync()
    {
        if (!await Message.Confirm(L["ConfirmationMessage"]))
        {
            return;
        }

        try
        {
            await AgentAppService.UpgradeAllAgentVersionsAsync();

            await LoadAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        await Message.Success(L["SuccessMessage"]);
    }

    private string GetStatusName(AgentStatus status) => status.GetLocalizedName(L);

    private static bool ContainsText(string? value, string search) =>
        !string.IsNullOrEmpty(value) && value.Contains(search, StringComparison.CurrentCultureIgnoreCase);

    private static string GetStatusDotClass(AgentStatus status) => status switch
    {
        AgentStatus.Running => "bg-emerald-500",
        AgentStatus.Error => "bg-red-500",
        AgentStatus.Creating or AgentStatus.Restarting => "bg-amber-500 animate-pulse",
        AgentStatus.Suspended => "bg-amber-500",
        AgentStatus.Stopped => "bg-slate-500",
        _ => "bg-slate-300 dark:bg-white/20"
    };

    private static string FormatTime(DateTime? value) =>
        value.HasValue ? value.Value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : "-";
}