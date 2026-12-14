using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class ModelProviders
{
    [Inject]
    private IAgentModelProviderAppService AgentModelProviderAppService { get; set; } = null!;

    private List<AgentModelProviderDefinitionDto>? _providers;

    protected override async Task OnInitializedAsync()
    {
        await LoadProvidersAsync();
    }

    private async Task LoadProvidersAsync()
    {
        try
        {
            _providers = await AgentModelProviderAppService.GetListAsync();
            await InvokeAsync(StateHasChanged);
        }
        catch (Exception ex)
        {
            _providers ??= [];
            await HandleErrorAsync(ex);
        }
    }

    private string FormatModalities(AgentModelModality modalities) =>
        string.Join(", ", Enum.GetValues<AgentModelModality>().Where(x => modalities.HasFlag(x)).Select(x => L[$"ModelProviderModality.{x}"]));

    private Task NewModelProviderClick(MouseEventArgs _args) => OpenUpsertModalAsync();

    private async Task OpenUpsertModalAsync(AgentModelProviderDefinitionDto? entity = null)
    {
        var result = await AppDialogService.OpenAsync<ModelProviderUpsertModal>(
            entity == null ? L["NewModelProvider"] : $"{L["EditModelProvider"]} - {entity.DisplayName}",
            new Dictionary<string, object?>
            {
                { nameof(ModelProviderUpsertModal.Id), entity?.EntityId }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Medium,
                FullWidth = true
            }
        );

        if (result != null)
        {
            await LoadProvidersAsync();
        }
    }

    private async Task DeleteEntityAsync(AgentModelProviderDefinitionDto entity)
    {
        if (entity.EntityId == null)
        {
            return;
        }

        try
        {
            if (await Message.Confirm(L["DeleteConfirmationMessage", entity.DisplayName]))
            {
                await AgentModelProviderAppService.DeleteAsync(entity.EntityId.Value);
                await LoadProvidersAsync();
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}