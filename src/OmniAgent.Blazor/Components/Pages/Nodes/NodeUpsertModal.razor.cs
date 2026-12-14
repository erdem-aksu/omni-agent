using System;
using System.IO;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Nodes;

namespace OmniAgent.Blazor.Components.Pages.Nodes;

public partial class NodeUpsertModal
{
    [Inject]
    private INodeAppService NodeAppService { get; set; } = null!;

    [Inject]
    private IValidator<NodeUpsertDto> Validator { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    private NodeUpsertDto? EditingEntity { get; set; }

    private bool Saving { get; set; }

    private string? TagsText
    {
        get => field;
        set
        {
            field = value;
            EditingEntity!.Tags = NodeTags.Parse(value);
        }
    }

    private static bool IsHttpsEndpoint(string? host) =>
        Uri.TryCreate(host, UriKind.Absolute, out var endpoint) && endpoint.Scheme == Uri.UriSchemeHttps;

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private const long MaxFileLength = 5242880;

    protected override async Task OnParametersSetAsync()
    {
        if (Id.HasValue)
        {
            try
            {
                var entity = await NodeAppService.GetAsync(Id.Value);

                EditingEntity = ObjectMapper.Map<NodeDto, NodeUpsertDto>(entity);
                _editContext = new EditContext(EditingEntity);
                TagsText = string.Join(", ", EditingEntity.Tags);
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);

                MudDialog.Cancel();
            }
        }
        else
        {
            EditingEntity = new NodeUpsertDto();
            _editContext = new EditContext(EditingEntity);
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
            var result = await NodeAppService.UpsertAsync(EditingEntity!);

            MudDialog.Close(DialogResult.Ok<object?>(result));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private void ResetConfigClick(MouseEventArgs _args) => ResetConfig();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }

    private async Task SaveCertFromFile(IBrowserFile file)
    {
        using var loading = AppStateManager.SetLoading();

        try
        {
            await using var stream = file.OpenReadStream(MaxFileLength);
            await using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);

            EditingEntity!.Config = Convert.ToBase64String(memoryStream.ToArray());
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private void ResetConfig()
    {
        EditingEntity!.Config = null!;
    }
}