using System;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentMcpServerUpsertModal
{
    [Inject]
    private IValidator<AgentMcpServerUpsertDto> Validator { get; set; } = null!;

    [Inject]
    private IAgentMcpAppService AgentMcpAppService { get; set; } = null!;

    [Parameter]
    public AgentMcpServerUpsertDto EditingEntity { get; set; } = new();

    [Parameter]
    public Guid? AgentId { get; set; }

    private EditContext? _editContext;

    private bool _canUseHostAccess;

    private bool _isLockedStdio;

    private bool _isTesting;

    private McpServerTestResultDto? _testResult;

    private McpServerCatalogItem? _catalogItem;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        _canUseHostAccess = await IsGrantedAsync(OmniAgentPermissions.AgentHostAccess);
        _isLockedStdio = !_canUseHostAccess && EditingEntity.TransportType == AgentMcpTransportType.Stdio;
    }

    protected override void OnInitialized()
    {
        _editContext ??= new EditContext(EditingEntity);
    }

    private async Task SaveClick(MouseEventArgs _args)
    {
        if (!await _editContext!.ValidateAsync())
        {
            return;
        }

        MudDialog.Close(DialogResult.Ok<object?>(EditingEntity));
    }

    private void CancelButtonClick(MouseEventArgs _args) => MudDialog.Cancel();

    private void AddHeaderClick(MouseEventArgs _args)
    {
        EditingEntity.Headers ??= [];
        EditingEntity.Headers.Add(new NameValueDto());
    }

    private void RemoveHeader(NameValueDto header) => EditingEntity.Headers?.Remove(header);

    private void ApplyCatalogItem(McpServerCatalogItem item)
    {
        _catalogItem = item;
        _testResult = null;

        EditingEntity.Name = item.Name;
        EditingEntity.TransportType = item.TransportType;
        EditingEntity.Endpoint = item.Endpoint;
        EditingEntity.Headers = item.HeaderName != null ? [new NameValueDto(item.HeaderName, string.Empty)] : null;
        EditingEntity.ApprovalMode = item.ApprovalMode ?? EditingEntity.ApprovalMode;
    }

    private async Task TestClick(MouseEventArgs _args)
    {
        if (!await _editContext!.ValidateAsync())
        {
            return;
        }

        _isTesting = true;
        _testResult = null;

        try
        {
            _testResult = await AgentMcpAppService.TestConnectionAsync(new McpServerTestRequestDto { AgentId = AgentId, Server = EditingEntity });
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
        finally
        {
            _isTesting = false;
        }
    }

    private async Task AuthorizeClick(MouseEventArgs _args)
    {
        try
        {
            var result = await AgentMcpAppService.GetMcpAuthUrlAsync(new GetMcpAuthUrlRequestDto { AgentId = AgentId, Endpoint = EditingEntity.Endpoint });

            if (result != null)
            {
                EditingEntity.OAuthStateKey = result.StateKey;
                await JSRuntime.InvokeVoidAsync("open", result.Url, "_blank");
            }
            else
            {
                await Notify.Error(L["McpOauthNotSupported"]);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}