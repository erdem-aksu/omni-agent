using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Nodes;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Nodes;

public partial class NodeDetail : IDisposable
{
    [Inject]
    private INodeAppService NodeAppService { get; set; } = null!;

    [Parameter]
    public Guid Id { get; set; }

    private NodeStatusDto? Status { get; set; }

    private NodeStatusRequestDto Filter { get; } = new() { PageSize = 10 };

    private bool HasUpsertPermission { get; set; }

    private readonly CancellationTokenSource _refreshCancellation = new();

    protected override async Task OnInitializedAsync()
    {
        HasUpsertPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Nodes.Upsert);

        _ = RefreshPeriodicallyAsync(_refreshCancellation.Token);
    }

    protected override Task OnParametersSetAsync() => LoadAsync(0);

    public void Dispose()
    {
        _refreshCancellation.Cancel();
        _refreshCancellation.Dispose();
    }

    private async Task LoadAsync(int pageIndex)
    {
        try
        {
            Filter.PageIndex = pageIndex;

            Status = await NodeAppService.GetStatusAsync(Id, Filter);

            if (Status.Agents.Count == 0 && Status.TotalCount > 0 && pageIndex > 0)
            {
                await LoadAsync((Status.TotalCount - 1) / Filter.PageSize);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);

            if (Status == null)
            {
                NavigationManager.NavigateTo("/nodes");
            }
        }
    }

    private async Task RefreshPeriodicallyAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await InvokeAsync(async () =>
                    {
                        await LoadAsync(Filter.PageIndex);
                        StateHasChanged();
                    }
                );
            }
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
    }

    private async Task OpenUpsertModalAsync()
    {
        var result = await AppDialogService.OpenAsync<NodeUpsertModal>(
            $"{L["EditNode"]} - {Status!.Name}",
            new Dictionary<string, object?>
            {
                { nameof(NodeUpsertModal.Id), Id }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        if (result != null)
        {
            await LoadAsync(Filter.PageIndex);
        }
    }

    private Task OnSearchChanged(string value)
    {
        Filter.Search = value;

        return LoadAsync(0);
    }

    private Task SetStatusFilter(AgentStatus? status)
    {
        Filter.Status = status;

        return LoadAsync(0);
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.PageSize = pageSize;

        return LoadAsync(0);
    }

    private string GetNodeStatusText() =>
        Status!.IsDisabled
            ? L["NodeDisabled"]
            : Status.IsOnline
                ? L["NodeOnline"]
                : L["NodeOffline"];

    private string GetNodeStatusBadgeClass() =>
        Status!.IsOnline
            ? "oa-badge-success"
            : Status.IsDisabled
                ? "oa-badge-danger"
                : "oa-badge-light";

    private string GetContainerStateText(string state) =>
        state switch
        {
            "running" => L["NodeContainerRunning"],
            "exited" => L["NodeContainerExited"],
            "missing" => L["NodeContainerMissing"],
            "unknown" => L["NodeContainerUnknown"],
            _ => state
        };

    private static string GetAgentStatusBadgeClass(AgentStatus status) =>
        status switch
        {
            AgentStatus.Creating or AgentStatus.Restarting => "oa-badge-info",
            AgentStatus.Running => "oa-badge-success",
            AgentStatus.Stopped => "oa-badge-dark",
            AgentStatus.Error => "oa-badge-danger",
            AgentStatus.Suspended => "oa-badge-warning",
            _ => "oa-badge-light"
        };
}