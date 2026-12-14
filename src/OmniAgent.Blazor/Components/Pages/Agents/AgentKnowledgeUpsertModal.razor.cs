using System;
using System.IO;
using System.Threading.Tasks;
using FluentValidation;
using Humanizer;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentKnowledgeUpsertModal
{
    [Inject]
    private IAgentKnowledgeAppService AgentKnowledgeAppService { get; set; } = null!;

    [Inject]
    private IValidator<AgentKnowledgeUpsertDto> Validator { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    [Parameter]
    public Guid AgentId { get; set; }

    private AgentKnowledgeUpsertDto? EditingEntity { get; set; }

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private bool Saving { get; set; }

    private const long MaxFileLength = 5242880;

    protected override async Task OnParametersSetAsync()
    {
        if (Id.HasValue)
        {
            try
            {
                var entity = await AgentKnowledgeAppService.GetKnowledgeAsync(Id.Value);

                EditingEntity = ObjectMapper.Map<AgentKnowledgeDto, AgentKnowledgeUpsertDto>(entity);
                _editContext = new EditContext(EditingEntity);
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);

                MudDialog.Cancel();
            }
        }
        else
        {
            EditingEntity = new AgentKnowledgeUpsertDto
            {
                AgentId = AgentId
            };
            _editContext = new EditContext(EditingEntity);
        }
    }

    private async Task FormSubmit()
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        using var loading = AppStateManager.SetLoading();

        Saving = true;

        try
        {
            await AgentKnowledgeAppService.UpsertKnowledgeAsync(EditingEntity!);

            MudDialog.Close(DialogResult.Ok<object?>(true));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private async Task SaveFile(IBrowserFile file)
    {
        using var loading = AppStateManager.SetLoading();

        try
        {
            if (file.Size > MaxFileLength)
            {
                throw new Exception(L["FileLengthExceeded", MaxFileLength.Bytes().Humanize()]);
            }

            await using var stream = file.OpenReadStream(MaxFileLength);
            await using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);

            if (EditingEntity == null)
            {
                return;
            }

            EditingEntity.FileName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.Name).ToLowerInvariant();
            EditingEntity.File = memoryStream.ToArray();
            EditingEntity.Content = null;
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }
}