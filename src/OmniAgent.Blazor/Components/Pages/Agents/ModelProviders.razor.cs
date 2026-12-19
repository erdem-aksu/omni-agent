using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Data;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class ModelProviders
{
    [Inject]
    private IAgentModelProviderAppService AgentModelProviderAppService { get; set; } = null!;

    private static readonly int[] PageSizeOptions = [12, 24, 48, 96];

    private PagedListDto<AgentModelProviderDefinitionDto>? _providers;

    private List<AgentModelProviderDefinitionDto> _builtInProviders = [];

    private bool _canManage;

    private PagedListRequestDto Filter { get; } = new() { PageSize = PageSizeOptions[0] };

    protected override async Task OnInitializedAsync()
    {
        _canManage = await IsGrantedAsync(OmniAgentPermissions.ModelProviders.Manage);

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            _builtInProviders = await AgentModelProviderAppService.GetBuiltInListAsync(Filter.Search);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        await LoadProvidersAsync(0);
    }

    private async Task LoadProvidersAsync(int pageIndex)
    {
        try
        {
            Filter.PageIndex = pageIndex;

            _providers = await AgentModelProviderAppService.GetPagedListAsync(Filter);

            if (_providers.Items.Count == 0 && _providers.TotalCount > 0 && pageIndex > 0)
            {
                await LoadProvidersAsync(_providers.TotalPages - 1);
            }
        }
        catch (Exception ex)
        {
            _providers ??= new();
            await HandleErrorAsync(ex);
        }
    }

    private Task OnSearchChanged(string value)
    {
        Filter.Search = value;
        return LoadAsync();
    }

    private Task OnPageSizeChanged(int pageSize)
    {
        Filter.PageSize = pageSize;
        return LoadProvidersAsync(0);
    }

    private Task ClearFilters() => OnSearchChanged("");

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
            await LoadProvidersAsync(Filter.PageIndex);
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
                await LoadProvidersAsync(Filter.PageIndex);
            }
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}