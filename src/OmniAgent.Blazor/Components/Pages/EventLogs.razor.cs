using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Blazor.Services;
using OmniAgent.EventLogs;

namespace OmniAgent.Blazor.Components.Pages;

public partial class EventLogs
{
    private static readonly IReadOnlyDictionary<string, string> FieldMap = new Dictionary<string, string>
    {
        { "Application", "Fields.Application" },
        { "RequestId", "Fields.RequestId" },
        { "RequestPath", "Fields.RequestPath" },
        { "UserId", "Fields.UserId" },
        { "SourceContext", "Fields.SourceContext" }
    };

    [Inject]
    private IEventLogAppService EventLogAppService { get; set; } = null!;

    [Inject]
    private GridRequestFactory GridRequestFactory { get; set; } = null!;

    private MudDataGrid<EventLogDto> Grid { get; set; } = null!;

    private EventLogDto? _expandedItem;

    private Dictionary<string, SortDefinition<EventLogDto>> _sortDefinitions = new()
    {
        [nameof(EventLogDto.TimeStamp)] = new(nameof(EventLogDto.TimeStamp), Descending: true, Index: 0, SortFunc: x => x.TimeStamp)
    };

    private void OnSortChanged(Dictionary<string, SortDefinition<EventLogDto>> sortDefinitions) =>
        _sortDefinitions = sortDefinitions;

    private async Task OnRowClick(DataGridRowClickEventArgs<EventLogDto> args)
    {
        if (_expandedItem == args.Item)
        {
            await Grid.CollapseAllHierarchy();
            _expandedItem = null;
            return;
        }

        _expandedItem = args.Item;
        await Grid.ToggleHierarchyVisibilityAsync(args.Item);
    }

    private async Task<GridData<EventLogDto>> ServerReload(GridState<EventLogDto> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        try
        {
            var input = GridRequestFactory.Create(Grid, state, FieldMap);

            var result = await EventLogAppService.GetGridPagedListAsync(input);

            return new GridData<EventLogDto> { Items = result.Data, TotalItems = result.Total };
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            return new GridData<EventLogDto> { Items = [], TotalItems = 0 };
        }
    }
}