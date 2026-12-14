using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Blazor.Services;
using OmniAgent.Permissions;
using Volo.Abp.Identity;
using IIdentityRoleAppService = OmniAgent.Identity.IIdentityRoleAppService;

namespace OmniAgent.Blazor.Components.Pages.Identity;

public partial class RoleManagement
{
    [Inject]
    private IIdentityRoleAppService RoleAppService { get; set; } = null!;

    private const string PermissionProviderName = "R";

    private MudDataGrid<IdentityRoleDto> Grid { get; set; } = null!;

    private bool HasCreatePermission { get; set; }
    private bool HasUpdatePermission { get; set; }
    private bool HasDeletePermission { get; set; }
    private bool HasManagePermissionsPermission { get; set; }

    private Guid? _lastClickedRoleId;
    private DateTime _lastClickTime;

    protected override async Task OnInitializedAsync()
    {
        await SetPermissionsAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task SetPermissionsAsync()
    {
        HasCreatePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Roles.Create);
        HasUpdatePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Roles.Update);
        HasDeletePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Roles.Delete);
        HasManagePermissionsPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Roles.ManagePermissions);
    }

    private async Task<GridData<IdentityRoleDto>> ServerReload(GridState<IdentityRoleDto> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        try
        {
            var input = MudGridTranslator.ToRequestDto(state, ignoreCase: Grid.FilterCaseSensitivity == DataGridFilterCaseSensitivity.CaseInsensitive);

            var result = await RoleAppService.GetGridPagedListAsync(input);

            return new GridData<IdentityRoleDto> { Items = result.Data, TotalItems = result.Total };
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            return new GridData<IdentityRoleDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OnRowClick(DataGridRowClickEventArgs<IdentityRoleDto> args)
    {
        var now = DateTime.UtcNow;

        if (_lastClickedRoleId == args.Item.Id && now - _lastClickTime < TimeSpan.FromMilliseconds(350))
        {
            _lastClickedRoleId = null;
            await OpenUpsertModalAsync(args.Item);
            return;
        }

        _lastClickedRoleId = args.Item.Id;
        _lastClickTime = now;
    }

    private Task NewRoleClick(MouseEventArgs _args) => OpenUpsertModalAsync();

    private async Task DeleteEntityAsync(IdentityRoleDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Name]))
            {
                await RoleAppService.DeleteAsync(entity.Id);

                await Grid.ReloadServerData();
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task OpenUpsertModalAsync(IdentityRoleDto? entity = null)
    {
        object? result;

        if (entity != null)
        {
            result = await AppDialogService.OpenAsync<RoleEditModal>(
                L["EditRole"],
                new Dictionary<string, object?>
                {
                    { "Id", entity.Id }
                },
                options: new DialogOptions
                {
                    MaxWidth = MaxWidth.Small,
                    FullWidth = true
                }
            );
        }
        else
        {
            result = await AppDialogService.OpenAsync<RoleCreateModal>(
                L["AddRole"],
                options: new DialogOptions
                {
                    MaxWidth = MaxWidth.Small,
                    FullWidth = true
                }
            );
        }

        if (result != null)
        {
            await Grid.ReloadServerData();
        }
    }

    private async Task OpenPermissionsModalAsync(IdentityRoleDto role)
    {
        if (!HasManagePermissionsPermission)
        {
            return;
        }

        await AppDialogService.OpenAsync<PermissionManagementModal>(
            $"{L["Permissions"]} - {role.Name}",
            new Dictionary<string, object?>
            {
                { nameof(PermissionManagementModal.ProviderName), PermissionProviderName },
                { nameof(PermissionManagementModal.ProviderKey), role.Id.ToString() }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Medium,
                FullWidth = true
            }
        );
    }
}