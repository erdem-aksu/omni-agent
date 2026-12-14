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

public partial class UserEditModal
{
    [Inject]
    private IIdentityUserAppService UserAppService { get; set; } = null!;

    [Inject]
    private IValidator<IdentityUserUpdateDto> Validator { get; set; } = null!;

    [Parameter]
    public Guid Id { get; set; }

    private IdentityUserDto? Entity { get; set; }

    private IdentityUserUpdateDto? EditingEntity { get; set; }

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

            var userRoleNames = (await UserAppService.GetRolesAsync(Id)).Items.Select(r => r.Name).ToList();

            UserRoles = [
                .. Roles.Select(
                    x => new NameValueDto<string, bool>
                    {
                        Name = x.Name,
                        Value = userRoleNames.Contains(x.Name)
                    }
                )
            ];

            Entity = await UserAppService.GetAsync(Id);

            EditingEntity = ObjectMapper.Map<IdentityUserDto, IdentityUserUpdateDto>(Entity);
            EditingEntity.RoleNames = [.. UserRoles.Where(x => x.Value).Select(x => x.Name)];
            _editContext = new EditContext(EditingEntity);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);

            MudDialog.Cancel();
        }
    }

    private void SetUserRoles(List<string> values)
    {
        if (EditingEntity == null)
        {
            return;
        }

        foreach (var role in UserRoles)
        {
            role.Value = values.Contains(role.Name);
        }

        EditingEntity.RoleNames = [.. UserRoles.Where(x => x.Value).Select(x => x.Name)];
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
            var result = await UserAppService.UpdateAsync(Id, EditingEntity);

            MudDialog.Close(DialogResult.Ok<object?>(result));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private async Task ConfirmEmail()
    {
        try
        {
            await UserAppService.SetEmailConfirmedAsync(Id);
            await OnParametersSetAsync();

            if (Entity is { } entity)
            {
                entity.EmailConfirmed = true;
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private Task ConfirmEmailClick(MouseEventArgs _args) => ConfirmEmail();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }
}