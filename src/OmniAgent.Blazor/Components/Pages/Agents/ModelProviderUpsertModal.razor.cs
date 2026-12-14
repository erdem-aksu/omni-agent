using System;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class ModelProviderUpsertModal
{
    [Inject]
    private IAgentModelProviderAppService AgentModelProviderAppService { get; set; } = null!;

    [Inject]
    private IValidator<AgentModelProviderUpsertDto> Validator { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    private AgentModelProviderUpsertDto? EditingEntity { get; set; }

    private bool Saving { get; set; }

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private bool LanguageEnabled
    {
        get => EditingEntity?.Modalities.HasFlag(AgentModelModality.Language) == true;
        set => SetModality(AgentModelModality.Language, value);
    }

    private bool ImageEnabled
    {
        get => EditingEntity?.Modalities.HasFlag(AgentModelModality.Image) == true;
        set => SetModality(AgentModelModality.Image, value);
    }

    private bool VideoEnabled
    {
        get => EditingEntity?.Modalities.HasFlag(AgentModelModality.Video) == true;
        set => SetModality(AgentModelModality.Video, value);
    }

    private bool AudioEnabled
    {
        get => EditingEntity?.Modalities.HasFlag(AgentModelModality.Audio) == true;
        set => SetModality(AgentModelModality.Audio, value);
    }

    private bool EmbeddingEnabled
    {
        get => EditingEntity?.Modalities.HasFlag(AgentModelModality.Embedding) == true;
        set => SetModality(AgentModelModality.Embedding, value);
    }

    private void SetModality(AgentModelModality modality, bool enabled)
    {
        if (EditingEntity == null)
        {
            return;
        }

        EditingEntity.Modalities = enabled
            ? EditingEntity.Modalities | modality
            : EditingEntity.Modalities & ~modality;
    }

    protected override async Task OnParametersSetAsync()
    {
        if (Id.HasValue)
        {
            try
            {
                var providers = await AgentModelProviderAppService.GetListAsync();
                var entity = providers.FirstOrDefault(x => x.EntityId == Id.Value);

                if (entity == null)
                {
                    MudDialog.Cancel();
                    return;
                }

                EditingEntity = new AgentModelProviderUpsertDto
                {
                    Id = entity.EntityId,
                    Slug = entity.Id,
                    DisplayName = entity.DisplayName,
                    Description = entity.Description,
                    ProtocolKind = entity.ProtocolKind ?? AgentModelProtocolIds.OpenAICompatible,
                    DefaultEndpoint = entity.DefaultEndpoint,
                    ModelsEndpoint = entity.ModelsEndpoint,
                    Modalities = entity.Modalities,
                    IsEnabled = entity.IsEnabled,
                    SupportsFunctionCalling = entity.SupportsFunctionCalling,
                    SupportsStreaming = entity.SupportsStreaming,
                    ContextLength = entity.ContextLength,
                    Fields = entity.Fields.Select(
                        f => new AgentModelProviderFieldUpsertDto
                        {
                            Name = f.Name,
                            Modality = f.Modality,
                            Type = f.Type,
                            Label = f.LabelKey ?? f.Label,
                            Options = f.Options,
                            Min = f.Min,
                            Max = f.Max,
                            MaxLength = f.MaxLength
                        }
                    ).ToList()
                };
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
            EditingEntity = new AgentModelProviderUpsertDto();
            _editContext = new EditContext(EditingEntity);
        }
    }

    private void AddField()
    {
        EditingEntity?.Fields.Add(new AgentModelProviderFieldUpsertDto { Modality = AgentModelModality.Language, Type = "string" });
    }

    private void RemoveField(AgentModelProviderFieldUpsertDto field)
    {
        EditingEntity?.Fields.Remove(field);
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
            var result = await AgentModelProviderAppService.UpsertAsync(EditingEntity!);

            MudDialog.Close(DialogResult.Ok(result));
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