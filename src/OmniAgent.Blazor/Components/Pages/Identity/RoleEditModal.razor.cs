using System;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using Volo.Abp.Identity;
using IIdentityRoleAppService = OmniAgent.Identity.IIdentityRoleAppService;

namespace OmniAgent.Blazor.Components.Pages.Identity;

public partial class RoleEditModal
{
    [Inject]
    private IIdentityRoleAppService RoleAppService { get; set; } = null!;

    [Inject]
    private IValidator<IdentityRoleUpdateDto> Validator { get; set; } = null!;

    [Parameter]
    public Guid Id { get; set; }

    private IdentityRoleUpdateDto? EditingEntity { get; set; }

    private bool Saving { get; set; }

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            var entity = await RoleAppService.GetAsync(Id);

            EditingEntity = ObjectMapper.Map<IdentityRoleDto, IdentityRoleUpdateDto>(entity);
            _editContext = new EditContext(EditingEntity);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);

            MudDialog.Cancel();
        }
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
            var result = await RoleAppService.UpdateAsync(Id, EditingEntity);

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