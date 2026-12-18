using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.ObjectExtending;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentLogsTab
{
    [Inject]
    private IAgentLogAppService AgentLogAppService { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter]
    public EventCallback RefreshRequested { get; set; }

    private IReadOnlyList<AgentLogDto> _items = [];

    private int _total;

    private int _page;

    private int _pageSize = 10;

    private bool _sortDescending = true;

    private DateTime? _fromDate;

    private DateTime? _toDate;

    private Guid? _expandedId;

    private bool _loading;

    private int _loadVersion;

    private bool HasDateFilter => _fromDate.HasValue || _toDate.HasValue;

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
        _expandedId = null;
        StateHasChanged();

        try
        {
            var input = new GridPagedResultRequestDto { Skip = _page * _pageSize, Top = _pageSize };

            input.Sorts.Add(new GridPagedResultRequestDto.GridSortDescriptor
            {
                Property = nameof(AgentLogDto.CreationTime),
                SortOrder = _sortDescending ? GridPagedResultRequestDto.GridSortOrder.Descending : GridPagedResultRequestDto.GridSortOrder.Ascending
            });

            if (_fromDate.HasValue)
            {
                input.Filters.Add(CreationTimeFilter(LocalDateToUtc(_fromDate)!.Value, GridPagedResultRequestDto.GridFilterOperator.GreaterThanOrEquals));
            }

            if (_toDate.HasValue)
            {
                input.Filters.Add(CreationTimeFilter(LocalDateToUtc(_toDate.Value.AddDays(1))!.Value, GridPagedResultRequestDto.GridFilterOperator.LessThan));
            }

            var result = await AgentLogAppService.GetLogsGridPagedListAsync(Agent.Id.Value, input);

            if (version != _loadVersion)
            {
                return;
            }

            _items = result.Data;
            _total = result.Total;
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

    private static GridPagedResultRequestDto.GridFilterDescriptor CreationTimeFilter(DateTime value, GridPagedResultRequestDto.GridFilterOperator filterOperator) => new()
    {
        Property = nameof(AgentLogDto.CreationTime),
        FilterValue = value.ToString("s", System.Globalization.CultureInfo.InvariantCulture),
        FilterOperator = filterOperator
    };

    private Dictionary<string, string> GetSortOptions() => new()
    {
        { nameof(AgentLogDto.CreationTime), L["CreationDate"] }
    };

    private Task OnFromDateChanged(DateTime? value)
    {
        _fromDate = value;
        return RefreshAsync();
    }

    private Task OnToDateChanged(DateTime? value)
    {
        _toDate = value;
        return RefreshAsync();
    }

    private Task ClearFilters()
    {
        _fromDate = null;
        _toDate = null;
        return RefreshAsync();
    }

    private Task OnSortChanged((string? Value, bool Descending) sort)
    {
        _sortDescending = sort.Descending;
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

    private void ToggleLog(Guid logId, bool expandable)
    {
        if (expandable)
        {
            _expandedId = _expandedId == logId ? null : logId;
        }
    }

    private Task CleanLogsClick(MouseEventArgs _args) => CleanLogsAsync();

    private string GetLocalizedLogMessage(AgentLogDto log) =>
        log.Message.StartsWith("AgentLog.") && log.Message.Length < 100
            ? log.NormalizeAndGetExtraProperties().Aggregate(L[log.Message].ToString(), (s, p) => s.Replace($"{{{p.Key}}}", NormalizePropertyValue(p.Value)))
            : log.Message;

    private List<NameValueDto> GetLogProperties(AgentLogDto log)
    {
        if (!log.Message.StartsWith("AgentLog.") || log.Message.Length >= 100)
        {
            return [];
        }

        var message = L[log.Message].ToString();

        return [
            .. log.NormalizeAndGetExtraProperties()
                .Where(p => !message.Contains($"{{{p.Key}}}"))
                .Select(p => new NameValueDto(L[p.Key].ToString(), NormalizePropertyValue(p.Value)))
                .Where(p => !string.IsNullOrWhiteSpace(p.Value))
        ];
    }

    private static bool IsDryRun(AgentLogDto log) => log.ExtraProperties.GetPropertyAs<bool>("DryRun");

    private async Task CleanLogsAsync()
    {
        if (!Agent.Id.HasValue)
        {
            return;
        }

        if (!await Message.Confirm(L["AgentLogsCleanConfirm"]))
        {
            return;
        }

        try
        {
            await AgentLogAppService.CleanAgentLogsAsync(Agent.Id.Value);

            await Message.Success(L["AgentLogsCleaned"]);

            await RefreshRequested.InvokeAsync();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private string NormalizePropertyValue(object? argValue)
    {
        if (argValue == null)
        {
            return string.Empty;
        }

        return argValue switch
        {
            string s => s,
            bool b => b ? L["True"] : L["False"],
            IEnumerable<object> enumerable => string.Join(", ", enumerable.Select(NormalizePropertyValue)),
            Enum e => e.GetLocalizedName(L),
            DateTime dt => dt.ToString("g", System.Globalization.CultureInfo.CurrentCulture),
            _ => argValue.ToString() ?? string.Empty
        };
    }
}