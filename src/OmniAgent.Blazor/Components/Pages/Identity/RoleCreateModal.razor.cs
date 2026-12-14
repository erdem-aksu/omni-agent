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

public partial class RoleCreateModal
{
    [Inject]
    private IIdentityRoleAppService RoleAppService { get; set; } = null!;

    [Inject]
    private IValidator<IdentityRoleCreateDto> Validator { get; set; } = null!;

    private IdentityRoleCreateDto NewEntity { get; set; } = new();

    private bool Saving { get; set; }

    private EditContext? _editContext;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    protected override void OnParametersSet()
    {
        _editContext ??= new EditContext(NewEntity);
    }

    private async Task FormSubmit()
    {
        if (!await _editContext!.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            var result = await RoleAppService.CreateAsync(NewEntity);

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