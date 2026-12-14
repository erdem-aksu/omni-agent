using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Data;
using OmniAgent.Permissions;
using OmniAgent.Nodes;

namespace OmniAgent.Blazor.Components.Pages.Nodes;

public partial class Nodes
{
    [Inject]
    private INodeAppService NodeAppService { get; set; } = null!;

    private List<NodeListDto>? Items { get; set; }

    private List<string> AllTags { get; set; } = [];

    private string? SearchText { get; set; }

    private NodeStatusFilter StatusFilter { get; set; }

    private NodeKind? KindFilter { get; set; }

    private string? TagFilter { get; set; }

    private bool HasUpsertPermission { get; set; }
    private bool HasDeletePermission { get; set; }

    private enum NodeStatusFilter
    {
        All,
        Online,
        Offline,
        Disabled
    }

    protected override async Task OnInitializedAsync()
    {
        await SetPermissionsAsync();
        await ReloadAsync();
    }

    private async Task SetPermissionsAsync()
    {
        HasUpsertPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Nodes.Upsert);
        HasDeletePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Nodes.Delete);
    }

    private async Task ReloadAsync()
    {
        try
        {
            var result = await NodeAppService.GetGridPagedListAsync(new GridPagedResultRequestDto { Top = 1000 });

            Items = result.Data.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            Items = [];
        }

        AllTags = Items.SelectMany(x => x.Tags).Distinct().Order().ToList();
        await InvokeAsync(StateHasChanged);
    }

    private List<NodeListDto> GetFilteredItems() =>
        Items!
            .Where(x => string.IsNullOrWhiteSpace(SearchText) || x.Name.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .Where(x => KindFilter == null || x.Kind == KindFilter)
            .Where(x => string.IsNullOrEmpty(TagFilter) || x.Tags.Contains(TagFilter))
            .Where(x => MatchesStatus(x, StatusFilter))
            .ToList();

    private static bool MatchesStatus(NodeListDto dto, NodeStatusFilter status) =>
        status switch
        {
            NodeStatusFilter.Online => !dto.IsDisabled && IsNodeOnline(dto),
            NodeStatusFilter.Offline => !dto.IsDisabled && !IsNodeOnline(dto),
            NodeStatusFilter.Disabled => dto.IsDisabled,
            _ => true
        };

    private int CountFor(NodeStatusFilter status) => Items!.Count(x => MatchesStatus(x, status));

    private void ClearFilters()
    {
        SearchText = null;
        StatusFilter = NodeStatusFilter.All;
        KindFilter = null;
        TagFilter = null;
    }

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

            await ReloadAsync();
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

            await OpenTokenModalAsync(L["NodeRegistrationToken"], result.Token, L["NodeRegistrationTokenHelp", result.ExpiresAtUtc.ToString("g")]);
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

                await ReloadAsync();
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
            await ReloadAsync();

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