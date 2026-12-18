using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Blazor.Services;
using OmniAgent.Data;
using OmniAgent.Identity;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Identity;

public partial class UserManagement
{
    [Inject]
    private IIdentityUserAppService UserAppService { get; set; } = null!;

    private const string PermissionProviderName = "U";

    private MudDataGrid<IdentityUserListDto> Grid { get; set; } = null!;

    private bool HasCreatePermission { get; set; }
    private bool HasUpdatePermission { get; set; }
    private bool HasDeletePermission { get; set; }
    private bool HasManagePermissionsPermission { get; set; }

    private IdentityUserGridPagedResultRequestDto GridRequest { get; set; } = new();

    private List<NameValueDto<Guid>> Roles { get; set; } = [];

    private Guid? _lastClickedUserId;
    private DateTime _lastClickTime;

    private EventCallback<bool?> EmailConfirmedChangedCallback =>
        EventCallback.Factory.Create<bool?>(this, OnEmailConfirmedChanged);

    protected override async Task OnInitializedAsync()
    {
        try
        {
            Roles = [.. (await UserAppService.GetAssignableRolesAsync()).Items.Select(r => new NameValueDto<Guid>(r.Name, r.Id))];
            Roles.Insert(0, new NameValueDto<Guid>(L["UserWithoutRole"], Guid.Empty));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        await SetPermissionsAsync();

        await InvokeAsync(StateHasChanged);
    }

    private async Task SetPermissionsAsync()
    {
        HasCreatePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Users.Create);
        HasUpdatePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Users.Update);
        HasDeletePermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Users.Delete);
        HasManagePermissionsPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Identity.Users.ManagePermissions);
    }

    private async Task<GridData<IdentityUserListDto>> ServerReload(GridState<IdentityUserListDto> state, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var input = MudGridTranslator.ToRequestDto<IdentityUserListDto, IdentityUserGridPagedResultRequestDto>(
            state,
            _ => new IdentityUserGridPagedResultRequestDto
            {
                Roles = GridRequest.Roles,
                EmailConfirmed = GridRequest.EmailConfirmed
            },
            ignoreCase: Grid.FilterCaseSensitivity == DataGridFilterCaseSensitivity.CaseInsensitive,
            localToUtc: LocalToUtc
        );

        try
        {
            var result = await UserAppService.GetGridPagedListAsync(input);

            return new GridData<IdentityUserListDto> { Items = result.Data, TotalItems = result.Total };
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);

            return new GridData<IdentityUserListDto> { Items = [], TotalItems = 0 };
        }
    }

    private async Task OnRowClick(DataGridRowClickEventArgs<IdentityUserListDto> args)
    {
        var now = DateTime.UtcNow;

        if (_lastClickedUserId == args.Item.Id && now - _lastClickTime < TimeSpan.FromMilliseconds(350))
        {
            _lastClickedUserId = null;
            await OpenUpsertModalAsync(args.Item);
            return;
        }

        _lastClickedUserId = args.Item.Id;
        _lastClickTime = now;
    }

    private Task OnRolesFilterChanged(IReadOnlyCollection<Guid>? values)
    {
        GridRequest.Roles = values?.ToList();
        return Grid.ReloadServerData();
    }

    private Task OnEmailConfirmedChanged(bool? value)
    {
        GridRequest.EmailConfirmed = value;
        return Grid.ReloadServerData();
    }

    private bool HasFilters =>
        Grid?.FilterDefinitions.Count > 0 || GridRequest.Roles is { Count: > 0 } || GridRequest.EmailConfirmed.HasValue;

    private async Task ResetAdvancedFilters()
    {
        GridRequest = new IdentityUserGridPagedResultRequestDto();

        // Clearing the column filters also reloads the server data.
        await Grid.ClearFiltersAsync();
    }

    private Task ResetAdvancedFiltersClick(MouseEventArgs _args) => ResetAdvancedFilters();

    private Task NewUserClick(MouseEventArgs _args) => OpenUpsertModalAsync();

    private async Task ResetTwoFactorAsync(IdentityUserListDto entity)
    {
        try
        {
            if (await Message.Confirm(L["ResetTwoFactorConfirmation", entity.Name]))
            {
                await UserAppService.ResetTwoFactorAsync(entity.Id);
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task DeleteEntityAsync(IdentityUserListDto entity)
    {
        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.Name]))
            {
                await UserAppService.DeleteAsync(entity.Id);

                await Grid.ReloadServerData();
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task OpenUpsertModalAsync(IdentityUserListDto? entity = null)
    {
        object? result;

        if (entity != null)
        {
            result = await AppDialogService.OpenAsync<UserEditModal>(
                $"{L["EditUser"]} - {entity.Name}",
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
            result = await AppDialogService.OpenAsync<UserCreateModal>(
                L["AddUser"],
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

    private async Task OpenTokenLimitModalAsync(IdentityUserListDto user)
    {
        await AppDialogService.OpenAsync<UserTokenLimitModal>(
            $"{L["TokenLimit"]} - {user.Name}",
            new Dictionary<string, object?>
            {
                { nameof(UserTokenLimitModal.Id), user.Id }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );
    }

    private async Task OpenPermissionsModalAsync(IdentityUserListDto user)
    {
        if (!HasManagePermissionsPermission)
        {
            return;
        }

        await AppDialogService.OpenAsync<PermissionManagementModal>(
            $"{L["Permissions"]} - {user.Name}",
            new Dictionary<string, object?>
            {
                { nameof(PermissionManagementModal.ProviderName), PermissionProviderName },
                { nameof(PermissionManagementModal.ProviderKey), user.Id.ToString() }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Medium,
                FullWidth = true
            }
        );
    }
}