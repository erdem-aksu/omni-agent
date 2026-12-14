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

public partial class AgentTextModelConfig
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter, EditorRequired]
    public Dictionary<AgentModelType, List<NameValueDto>> AvailableModels { get; set; } = null!;

    [Parameter]
    public List<AgentModelProviderDefinitionDto> ProviderDefinitions { get; set; } = [];

    [Parameter]
    public EventCallback<(AgentModelType ModelType, string? ChangedProviderType)> ReloadModelsRequested { get; set; }

    private bool ShowChatSystemPrompt =>
        Agent.ModelConfig.Type switch
        {
            AgentModelProviderIds.OpenAI or AgentModelProviderIds.AzureOpenAI or AgentModelProviderIds.Anthropic or AgentModelProviderIds.Xai or AgentModelProviderIds.OpenRouter => true,
            _ => ProviderDefinitions.FirstOrDefault(x => string.Equals(x.Id, Agent.ModelConfig.Type, StringComparison.OrdinalIgnoreCase))?.ProtocolKind is AgentModelProtocolIds.OpenAICompatible or AgentModelProtocolIds.Anthropic
        };

    private AgentModelProviderDefinitionDto? SelectedTextProvider =>
        ProviderDefinitions.FirstOrDefault(x => string.Equals(x.Id, Agent.ModelConfig.Type, StringComparison.OrdinalIgnoreCase));

    private Task<VirtualizedAutocompleteResult<string>> LoadTextModelItemsAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        var models = AvailableModels.GetValueOrDefault(AgentModelType.Text) ?? [];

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

    private void OnTextModelChanged(string? value) => Agent.ModelConfig.Model = value;

    private async Task OnProviderTypeChanged(string value)
    {
        Agent.ModelConfig.Type = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Text, Agent.ModelConfig.Type));
    }

    private async Task OnApiKeyChanged(string? value)
    {
        Agent.ModelConfig.ApiKey = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Text, null));
    }

    private async Task OnEndpointChanged(string? value)
    {
        Agent.ModelConfig.Endpoint = value;
        await ReloadModelsRequested.InvokeAsync((AgentModelType.Text, Agent.ModelConfig.Type));
    }
}