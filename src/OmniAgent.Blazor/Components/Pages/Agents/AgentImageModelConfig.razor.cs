using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using OmniAgent.Agents;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Data;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentImageModelConfig
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter, EditorRequired]
    public Dictionary<AgentModelType, List<NameValueDto>> AvailableModels { get; set; } = null!;

    [Parameter]
    public List<AgentModelProviderDefinitionDto> ProviderDefinitions { get; set; } = [];

    [Parameter]
    public EventCallback<(AgentModelType ModelType, string? ChangedProviderType)> ReloadModelsRequested { get; set; }

    private AgentModelProviderDefinitionDto? SelectedImageProvider =>
        ProviderDefinitions.FirstOrDefault(x => string.Equals(x.Id, Agent.ModelConfig.ImageType, StringComparison.OrdinalIgnoreCase));

    private Task<VirtualizedAutocompleteResult<string>> LoadImageModelItemsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        var models = AvailableModels.GetValueOrDefault(AgentModelType.Image) ?? [];

        var modelValues = models.Select(m => m.Value).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
        var searchText = request.SearchText;

        var filtered = string.IsNullOrWhiteSpace(searchText)
            ? modelValues
            : modelValues.Contains(searchText)
                ? modelValues.Where(m => m.Contains(searchText, StringComparison.OrdinalIgnoreCase)).ToList()
                : [searchText, .. modelValues.Where(m => m.Contains(searchText, StringComparison.OrdinalIgnoreCase))];

        var page = filtered.Skip(request.StartIndex).Take(request.Count).ToList();

        return Task.FromResult(new VirtualizedAutocompleteResult<string>(page, filtered.Count));
    }

    private void OnImageModelChanged(string? value) => Agent.ModelConfig.ImageModel = value;

    private async Task OnImageProviderTypeChanged(string? value)
    {
        Agent.ModelConfig.ImageType = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Image, Agent.ModelConfig.ImageType));
    }

    private async Task OnImageApiKeyChanged(string? value)
    {
        Agent.ModelConfig.ImageApiKey = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Image, null));
    }

    private async Task OnImageEndpointChanged(string? value)
    {
        Agent.ModelConfig.ImageEndpoint = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Image, Agent.ModelConfig.ImageType));
    }

}