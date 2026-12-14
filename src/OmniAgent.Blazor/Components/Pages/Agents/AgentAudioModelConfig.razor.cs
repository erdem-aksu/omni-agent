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

public partial class AgentAudioModelConfig
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter, EditorRequired]
    public Dictionary<AgentModelType, List<NameValueDto>> AvailableModels { get; set; } = null!;

    [Parameter]
    public List<AgentModelProviderDefinitionDto> ProviderDefinitions { get; set; } = [];

    [Parameter]
    public EventCallback<(AgentModelType ModelType, string? ChangedProviderType)> ReloadModelsRequested { get; set; }

    private AgentModelProviderDefinitionDto? SelectedAudioProvider =>
        ProviderDefinitions.FirstOrDefault(x => string.Equals(x.Id, Agent.ModelConfig.AudioType, StringComparison.OrdinalIgnoreCase));

    private Task<VirtualizedAutocompleteResult<string>> LoadAudioModelItemsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        var models = AvailableModels.GetValueOrDefault(AgentModelType.Audio) ?? [];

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

    private void OnAudioModelChanged(string? value) => Agent.ModelConfig.AudioModel = value;

    private async Task OnAudioProviderTypeChanged(string? value)
    {
        Agent.ModelConfig.AudioType = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Audio, Agent.ModelConfig.AudioType));
    }

    private async Task OnAudioApiKeyChanged(string? value)
    {
        Agent.ModelConfig.AudioApiKey = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Audio, null));
    }

    private async Task OnAudioEndpointChanged(string? value)
    {
        Agent.ModelConfig.AudioEndpoint = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Audio, Agent.ModelConfig.AudioType));
    }

}