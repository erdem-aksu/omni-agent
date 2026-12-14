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

public partial class AgentEmbeddingModelConfig
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter, EditorRequired]
    public Dictionary<AgentModelType, List<NameValueDto>> AvailableModels { get; set; } = null!;

    [Parameter]
    public List<AgentModelProviderDefinitionDto> ProviderDefinitions { get; set; } = [];

    [Parameter]
    public EventCallback<(AgentModelType ModelType, string? ChangedProviderType)> ReloadModelsRequested { get; set; }

    private AgentModelProviderDefinitionDto? SelectedEmbeddingProvider =>
        ProviderDefinitions.FirstOrDefault(x => string.Equals(x.Id, Agent.ModelConfig.EmbeddingType, StringComparison.OrdinalIgnoreCase));

    private Task<VirtualizedAutocompleteResult<string>> LoadEmbeddingModelItemsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        var models = AvailableModels.GetValueOrDefault(AgentModelType.Embedding) ?? [];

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

    private void OnEmbeddingModelChanged(string? value) => Agent.ModelConfig.EmbeddingModel = value;

    private async Task OnEmbeddingProviderTypeChanged(string? value)
    {
        Agent.ModelConfig.EmbeddingType = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Embedding, Agent.ModelConfig.EmbeddingType));
    }

    private async Task OnEmbeddingApiKeyChanged(string? value)
    {
        Agent.ModelConfig.EmbeddingApiKey = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Embedding, null));
    }

    private async Task OnEmbeddingEndpointChanged(string? value)
    {
        Agent.ModelConfig.EmbeddingEndpoint = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Embedding, Agent.ModelConfig.EmbeddingType));
    }
}