using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Permissions;
using OmniAgent.Nodes;

namespace OmniAgent.Blazor.Components.Pages.Nodes;

public partial class Nodes
{
    [Inject]
    private INodeAppService NodeAppService { get; set; } = null!;

    private NodePagedListDto? Items { get; set; }

    private NodeListRequestDto Filter { get; } = new() { PageSize = 12 };

    private NameValueDto? _selectedTag;

    private bool HasUpsertPermission { get; set; }
    private bool HasDeletePermission { get; set; }

    protected override async Task OnInitializedAsync()
    {
        HasUpsertPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Nodes.Upsert);
        HasDeletePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Nodes.Delete);

        await LoadAsync(0);
    }

    private async Task LoadAsync(int pageIndex)
    {
        try
        {
            Filter.PageIndex = pageIndex;

            Items = await NodeAppService.GetPagedListAsync(Filter);

            if (Items.Items.Count == 0 && Items.TotalCount > 0 && pageIndex > 0)
            {
                await LoadAsync(Items.TotalPages - 1);
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            Items = new();
        }
    }

    private Task OnSearchChanged(string value)
    {
        Filter.Search = value;
        return LoadAsync(0);
    }

    private Task OnKindFilterChanged(NodeKind? value)
    {
        Filter.Kind = value;
        return LoadAsync(0);
    }

    private Task OnTagFilterChanged(NameValueDto? value)
    {
        _selectedTag = value;
        Filter.Tag = value?.Value;
        return LoadAsync(0);
    }

    private async Task<VirtualizedAutocompleteResult<NameValueDto>> LoadTagsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        try
        {
            var result = await NodeAppService.GetTagSelectListAsync(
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

            return new VirtualizedAutocompleteResult<NameValueDto>(result.Data, result.Total);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        return new VirtualizedAutocompleteResult<NameValueDto>([], 0);
    }

    private Task SetStatusFilter(NodeStatusFilter value)
    {
        Filter.Status = value;
        return LoadAsync(0);
    }

    private bool HasFilters =>
        !string.IsNullOrWhiteSpace(Filter.Search) || Filter.Status != NodeStatusFilter.All || Filter.Kind != null || Filter.Tag != null;

    private Task ClearFilters()
    {
        Filter.Search = null;
        Filter.Status = NodeStatusFilter.All;
        Filter.Kind = null;
        Filter.Tag = null;
        _selectedTag = null;
        return LoadAsync(0);
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.PageSize = pageSize;
        return LoadAsync(0);
    }

    private int CountFor(NodeStatusFilter status) => status switch
    {
        NodeStatusFilter.Online => Items!.OnlineCount,
        NodeStatusFilter.Offline => Items!.OfflineCount,
        NodeStatusFilter.Disabled => Items!.DisabledCount,
        _ => Items!.OnlineCount + Items.OfflineCount + Items.DisabledCount
    };

    private string GetStatusFilterName(NodeStatusFilter status) =>
        status switch
        {
            NodeStatusFilter.Online => L["NodeOnline"],
            NodeStatusFilter.Offline => L["NodeOffline"],
            NodeStatusFilter.Disabled => L["NodeDisabled"],
            _ => L["All"]
        };

    private async Task SetDisabledAsync(NodeListDto entity, bool isDisabled)
    {
        try
        {
            if (isDisabled && !await Message.Confirm(L["DisableNodeConfirmation", entity.Name]))
            {
                return;
            }

            await NodeAppService.SetDisabledAsync(entity.Id, isDisabled);

            await LoadAsync(Filter.PageIndex);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task NewRegistrationTokenClick()
    {
        try
        {
            var result = await NodeAppService.CreateRegistrationTokenAsync();

            await OpenTokenModalAsync(L["NodeRegistrationToken"], result.Token, L["NodeRegistrationTokenHelp", FormatDateTime(result.ExpiresAtUtc)]);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task OpenTokenModalAsync(string title, string token, string? helpText = null)
    {
        await AppDialogService.OpenAsync<NodeTokenModal>(
            title,
            new Dictionary<string, object?>
            {
                { nameof(NodeTokenModal.Token), token },
                { nameof(NodeTokenModal.TokenLabel), title },
                { nameof(NodeTokenModal.HelpText), helpText }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );
    }

    private Task NewNodeClick(MouseEventArgs _args) => OpenUpsertModalAsync();

    private async Task DeleteEntityAsync(NodeListDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Name]))
            {
                await NodeAppService.DeleteAsync(entity.Id);

                await LoadAsync(Filter.PageIndex);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task OpenUpsertModalAsync(NodeListDto? entity = null)
    {
        var result = await AppDialogService.OpenAsync<NodeUpsertModal>(
            entity == null ? L["AddNode"] : $"{L["EditNode"]} - {entity.Name}",
            new Dictionary<string, object?>
            {
                { nameof(NodeUpsertModal.Id), entity?.Id }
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

            if (entity == null && result is NodeDto createdNode)
            {
                await ShowNewTokenAsync(createdNode.Id);
            }
        }
    }

    private async Task RegenerateTokenClick(NodeListDto entity)
    {
        if (!await Message.Confirm(L["RegenerateNodeTokenConfirmation"]))
        {
            return;
        }

        await ShowNewTokenAsync(entity.Id);
    }

    private async Task ShowNewTokenAsync(Guid nodeId)
    {
        try
        {
            var token = await NodeAppService.RegenerateTokenAsync(nodeId);

            await OpenTokenModalAsync(L["NodeToken"], token);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private static bool IsNodeOnline(NodeListDto dto)
    {
        if (dto.LastHeartbeatAtUtc == null || dto.OfflineSinceUtc != null)
        {
            return false;
        }

        var lastHeartbeat = dto.LastHeartbeatAtUtc.Value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(dto.LastHeartbeatAtUtc.Value, DateTimeKind.Utc)
            : dto.LastHeartbeatAtUtc.Value;

        return DateTime.UtcNow - lastHeartbeat <= TimeSpan.FromSeconds(NodeConsts.OnlineThresholdSeconds);
    }

    private string GetNodeStatusBadgeClass(NodeListDto dto) =>
        dto.IsDisabled || dto.OfflineSinceUtc != null
            ? "oa-badge-danger"
            : IsNodeOnline(dto)
                ? "oa-badge-success"
                : "oa-badge-light";

    private string GetNodeStatusText(NodeListDto dto) =>
        dto.IsDisabled
            ? L["NodeDisabled"]
            : IsNodeOnline(dto)
                ? L["NodeOnline"]
                : dto.OfflineSinceUtc != null || dto.Kind == NodeKind.LocalWorker
                    ? L["NodeOffline"]
                    : L["NodeNoHeartbeat"];

    private static string GetCapabilitiesText(NodeListDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Capabilities))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(dto.Capabilities);

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return dto.Capabilities;
            }

            return string.Join(
                ", ",
                document.RootElement
                    .EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => x.GetString())
            );
        }
        catch (JsonException)
        {
            return dto.Capabilities;
        }
    }
}