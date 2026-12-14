using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using Volo.Abp.AspNetCore.Components.Web.Configuration;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.PermissionManagement;

namespace OmniAgent.Blazor.Components.Pages.Identity;

public partial class PermissionManagementModal
{
    [Inject]
    private IPermissionAppService PermissionAppService { get; set; } = null!;

    [Inject]
    private ICurrentApplicationConfigurationCacheResetService CurrentApplicationConfigurationCacheResetService { get; set; } = null!;

    [Inject]
    private IPermissionDefinitionManager PermissionDefinitionManager { get; set; } = null!;

    [Parameter]
    public string ProviderName { get; set; } = null!;

    [Parameter]
    public string ProviderKey { get; set; } = null!;

    [Parameter]
    public string? EntityDisplayName { get; set; }

    private IReadOnlyList<PermissionDefinition> PermissionDefinitions { get; set; } = new List<PermissionDefinition>();

    private List<PermissionGrantInfoDto> Permissions { get; set; } = [];

    private List<PermissionGrantInfoDto> DisabledPermissions { get; set; } = [];

    private int GrantedPermissionCount { get; set; }
    private int NotGrantedPermissionCount { get; set; }

    private bool Saving { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            var result = await PermissionAppService.GetAsync(ProviderName, ProviderKey);

            EntityDisplayName ??= result.EntityDisplayName;

            Permissions.Clear();
            GrantedPermissionCount = 0;
            NotGrantedPermissionCount = 0;

            foreach (var permission in result.Groups.SelectMany(x => x.Permissions))
            {
                Permissions.Add(permission);

                if (permission.IsGranted && permission.GrantedProviders.All(x => x.ProviderName != ProviderName))
                {
                    DisabledPermissions.Add(permission);
                    continue;
                }

                if (permission.IsGranted)
                {
                    GrantedPermissionCount++;
                }
                else
                {
                    NotGrantedPermissionCount++;
                }
            }

            PermissionDefinitions = [
                .. (await PermissionDefinitionManager.GetPermissionsAsync())
                    .Where(pd => Permissions.Any(p => p.Name == pd.Name))
            ];
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private void CloseModal()
    {
        MudDialog.Cancel();
    }

    private Task SaveClick(MouseEventArgs _args) => SaveAsync();

    private List<(PermissionDefinition Definition, int Depth)> GetFlattenedPermissions()
    {
        var result = new List<(PermissionDefinition Definition, int Depth)>();

        void Visit(PermissionDefinition definition, int depth)
        {
            result.Add((definition, depth));
            foreach (var child in definition.Children)
            {
                Visit(child, depth + 1);
            }
        }

        foreach (var root in PermissionDefinitions.Where(p => p.Parent == null))
        {
            Visit(root, 0);
        }

        return result;
    }

    private bool IsPermissionGranted(PermissionDefinition definition) =>
        Permissions.Any(p => p.Name == definition.Name && p.IsGranted);

    private EventCallback<bool> PermissionCheckChanged(PermissionDefinition definition) =>
        EventCallback.Factory.Create<bool>(this, value => OnPermissionCheckedChanged(definition, value));

    private void OnPermissionCheckedChanged(PermissionDefinition definition, bool value)
    {
        var permission = Permissions.FirstOrDefault(p => p.Name == definition.Name);
        if (permission != null)
        {
            SetPermissionGrant(permission, value);
        }
    }

    private async Task SaveAsync()
    {
        Saving = true;

        try
        {
            var updateDto = new UpdatePermissionsDto
            {
                Permissions = [
                    .. Permissions
                        .Select(p => new UpdatePermissionDto { IsGranted = p.IsGranted, Name = p.Name })
                ]
            };

            await PermissionAppService.UpdateAsync(ProviderName, ProviderKey, updateDto);

            await CurrentApplicationConfigurationCacheResetService.ResetAsync();

            MudDialog.Close(DialogResult.Ok<object?>(true));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private bool IsDisabledPermission(PermissionDefinition permissionDefinition)
    {
        return DisabledPermissions.Any(x => x.Name == permissionDefinition.Name);
    }

    private bool IsDisabledPermission(PermissionGrantInfoDto permissionInfo)
    {
        return DisabledPermissions.Contains(permissionInfo);
    }

    private string GetShownName(PermissionDefinition permissionDefinition)
    {
        if (!IsDisabledPermission(permissionDefinition))
        {
            return permissionDefinition.DisplayName.Localize(StringLocalizerFactory);
        }

        var grantedProviders = Permissions
            .Where(x => x.Name == permissionDefinition.Name)
            .SelectMany(x => x.GrantedProviders)
            .Where(x => x.ProviderName != ProviderName)
            .Select(x => x.ProviderName)
            .JoinAsString(", ");

        return $"{permissionDefinition.DisplayName.Localize(StringLocalizerFactory)} ({grantedProviders})";
    }

    private void SetPermissionGrant(PermissionGrantInfoDto permission, bool value)
    {
        if (permission.IsGranted == value)
        {
            return;
        }

        if (value)
        {
            GrantedPermissionCount++;
            NotGrantedPermissionCount--;
        }
        else
        {
            GrantedPermissionCount--;
            NotGrantedPermissionCount++;
        }

        permission.IsGranted = value;
    }
}