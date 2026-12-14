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

public partial class AgentVideoModelConfig
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter, EditorRequired]
    public Dictionary<AgentModelType, List<NameValueDto>> AvailableModels { get; set; } = null!;

    [Parameter]
    public List<AgentModelProviderDefinitionDto> ProviderDefinitions { get; set; } = [];

    [Parameter]
    public EventCallback<(AgentModelType ModelType, string? ChangedProviderType)> ReloadModelsRequested { get; set; }

    private AgentModelProviderDefinitionDto? SelectedVideoProvider =>
        ProviderDefinitions.FirstOrDefault(x => string.Equals(x.Id, Agent.ModelConfig.VideoType, StringComparison.OrdinalIgnoreCase));

    private Task<VirtualizedAutocompleteResult<string>> LoadVideoModelItemsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        var models = AvailableModels.GetValueOrDefault(AgentModelType.Video) ?? [];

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

    private void OnVideoModelChanged(string? value) => Agent.ModelConfig.VideoModel = value;

    private async Task OnVideoProviderTypeChanged(string? value)
    {
        Agent.ModelConfig.VideoType = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Video, Agent.ModelConfig.VideoType));
    }

    private async Task OnVideoApiKeyChanged(string? value)
    {
        Agent.ModelConfig.VideoApiKey = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Video, null));
    }

    private async Task OnVideoEndpointChanged(string? value)
    {
        Agent.ModelConfig.VideoEndpoint = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Video, Agent.ModelConfig.VideoType));
    }

}