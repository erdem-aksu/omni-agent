using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Data;
using Volo.Abp.Identity;
using IIdentityUserAppService = OmniAgent.Identity.IIdentityUserAppService;

namespace OmniAgent.Blazor.Components.Pages.Identity;

public partial class UserCreateModal
{
    [Inject]
    private IIdentityUserAppService UserAppService { get; set; } = null!;

    [Inject]
    private IValidator<IdentityUserCreateDto> Validator { get; set; } = null!;

    private IdentityUserCreateDto? NewEntity { get; set; }

    private IReadOnlyList<IdentityRoleDto> Roles { get; set; } = new List<IdentityRoleDto>();

    private NameValueDto<string, bool>[] UserRoles = [];

    private bool Saving { get; set; }

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            Roles = (await UserAppService.GetAssignableRolesAsync()).Items;

            UserRoles = [
                .. Roles.Select(
                    x => new NameValueDto<string, bool>
                    {
                        Name = x.Name,
                        Value = x.IsDefault
                    }
                )
            ];

            NewEntity = new IdentityUserCreateDto();
            _editContext = new EditContext(NewEntity);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);

            MudDialog.Cancel();
        }
    }

    private void SetUserRoles(List<string> values)
    {
        if (NewEntity == null)
        {
            return;
        }

        foreach (var role in UserRoles)
        {
            role.Value = values.Contains(role.Name);
        }

        NewEntity.RoleNames = [.. UserRoles.Where(x => x.Value).Select(x => x.Name)];
    }

    private async Task FormSubmit()
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            var result = await UserAppService.CreateAsync(NewEntity);

            MudDialog.Close(DialogResult.Ok<object?>(result));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }
}