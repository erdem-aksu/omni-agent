using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.AuditLogs;
using OmniAgent.Blazor.Services;

namespace OmniAgent.Blazor.Components.Pages;

public partial class AuditLogs
{
    [Inject]
    private IAuditLogAppService AuditLogAppService { get; set; } = null!;

    private MudDataGrid<AuditLogDto> Grid { get; set; } = null!;

    private AuditLogDto? _expandedItem;

    private async Task OnRowClick(DataGridRowClickEventArgs<AuditLogDto> args)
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

    private async Task<GridData<AuditLogDto>> ServerReload(GridState<AuditLogDto> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        try
        {
            var input = MudGridTranslator.ToRequestDto(state, ignoreCase: Grid.FilterCaseSensitivity == DataGridFilterCaseSensitivity.CaseInsensitive, localToUtc: LocalToUtc);

            var result = await AuditLogAppService.GetGridPagedListAsync(input);

            return new GridData<AuditLogDto> { Items = result.Data, TotalItems = result.Total };
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            return new GridData<AuditLogDto> { Items = [], TotalItems = 0 };
        }
    }
}