using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Localization;
using Volo.Abp.Authorization;

namespace OmniAgent.Blazor;

public abstract class OmniAgentComponentBase : OmniAgentOwningComponentBase
{
    protected OmniAgentComponentBase()
    {
        LocalizationResource = typeof(OmniAgentResource);
    }

    protected async Task ShowValidationErrors<TModel>(FluentValidator<TModel> validator)
    {
        await AppDialogService.OpenAsync<ValidationModal>(
            L["Warning"],
            new Dictionary<string, object?>
            {
                { "Errors", validator.GetValidationMessages().Select(p => new Dictionary<string, string> { { p.Key, p.Value } }).ToList() }
            }
        );
    }

    protected async Task<bool> IsGrantedAsync(string permissionName)
    {
        var authorizationResult = await AuthorizationService.AuthorizeAsync(permissionName);

        return authorizationResult.Succeeded;
    }

    protected async Task<bool> IsGrantedAsync(bool requireAll = false, params string[] permissionNames)
    {
        var authorizationResult = await AuthorizationService.AuthorizeAsync(null!, [new PermissionsRequirement(permissionNames, requireAll)]);

        return authorizationResult.Succeeded;
    }

    protected async Task<bool> CheckPermissionAsync(string permissionName, bool isPage = false, bool closeDialog = false)
    {
        var authorizationResult = await AuthorizationService.AuthorizeAsync(permissionName);

        if (authorizationResult.Succeeded)
        {
            return true;
        }

        if (isPage)
        {
            NavigationManager.NavigateTo("/unauthorized");
        }
        else
        {
            await Notify.Error(L["UnauthorizedAccessMessage"], L["UnauthorizedAccess"]);
        }

        return false;
    }

    protected async Task<bool> CheckPermissionAsync(bool isPage = false, bool closeDialog = false, bool requireAll = false, params string[] permissionNames)
    {
        var authorizationResult = await AuthorizationService.AuthorizeAsync(null!, [new PermissionsRequirement(permissionNames, requireAll)]);

        if (authorizationResult.Succeeded)
        {
            return true;
        }

        if (isPage)
        {
            NavigationManager.NavigateTo("/unauthorized");
        }
        else
        {
            await Notify.Error(L["UnauthorizedAccessMessage"], L["UnauthorizedAccess"]);
        }

        return false;
    }

    protected List<NameValueDto<TEnum>> GetEnumSelectList<TEnum>() where TEnum : struct, Enum
    {
        return [
            .. Enum.GetValues<TEnum>()
                .Select(e => new NameValueDto<TEnum>(e.GetLocalizedName(L), e))
        ];
    }

    protected List<NameValueDto<object>> GetEnumSelectList(Type enumType)
    {
        if (!enumType.IsEnum)
        {
            throw new ArgumentException("Provided type must be an enum.", nameof(enumType));
        }

        var values = Enum.GetValues(enumType).Cast<Enum>();

        return [
            .. values
                .Select(e => new NameValueDto<object>(e.GetLocalizedName(L), e))
        ];
    }

    protected List<NameValueDto<TEnum>> GetEnumSelectListWith<TEnum>(params TEnum[] include) where TEnum : struct, Enum
    {
        return [
            .. Enum.GetValues<TEnum>()
                .Where(include.Contains)
                .Select(e => new NameValueDto<TEnum>(e.GetLocalizedName(L), e))
        ];
    }

    protected List<NameValueDto<TEnum>> GetEnumSelectListWithout<TEnum>(params TEnum[] exclude) where TEnum : struct, Enum
    {
        return [
            .. Enum.GetValues<TEnum>()
                .Where(e => !exclude.Contains(e))
                .Select(e => new NameValueDto<TEnum>(e.GetLocalizedName(L), e))
        ];
    }
}