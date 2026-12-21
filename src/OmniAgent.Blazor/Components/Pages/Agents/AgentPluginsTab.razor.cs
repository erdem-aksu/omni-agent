using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Extensions;
using OmniAgent.Nodes;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentPluginsTab
{
    [Inject]
    private AgentPluginManager AgentPluginManager { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; }

    [Parameter]
    public NodeKind? AgentNodeKind { get; set; }

    private List<AgentPluginDefinition> AvailablePlugins = [];
    private List<AgentPluginDefinition> FilteredPlugins = [];

    private int PluginHalfCount => (FilteredPlugins.Count + 1) / 2;

    private string SearchText = "";

    private string? _expandedPluginName;

    private ListFilter _enabledFilter = ListFilter.All;

    private bool _canUseHostAccess;

    private Task OnPluginExpandChanged(string pluginName, bool expanded)
    {
        _expandedPluginName = expanded ? pluginName : null;
        StateHasChanged();
        return Task.CompletedTask;
    }

    protected override async Task OnInitializedAsync()
    {
        _canUseHostAccess = await IsGrantedAsync(OmniAgentPermissions.AgentHostAccess);
    }

    private bool IsLocked(AgentPluginDefinition plugin) => GetLockReason(plugin) != null;

    private string? GetLockReason(AgentPluginDefinition plugin)
    {
        if (plugin.RequiresHostAccess && !_canUseHostAccess)
        {
            return L["HostAccessPluginLocked"].Value;
        }

        return AgentNodeKind.HasValue && !plugin.SupportsNodeKind(AgentNodeKind.Value)
            ? L["PluginNotSupportedOnNodeKind", AgentNodeKind.Value.GetLocalizedName(L)].Value
            : null;
    }

    protected override Task OnParametersSetAsync()
    {
        LoadPlugins();

        foreach (var plugin in AvailablePlugins)
        {
            if (Agent.Plugins.All(p => p.PluginName != plugin.Name))
            {
                Agent.Plugins.Add(
                    new AgentPluginUpsertDto
                    {
                        PluginName = plugin.Name,
                        IsEnabled = false,
                        Configuration = new AgentPluginConfigurationDictionary()
                    }
                );
            }
        }

        Agent.Plugins.RemoveAll(p => AvailablePlugins.All(ap => ap.Name != p.PluginName));

        return Task.CompletedTask;
    }

    private void LoadPlugins()
    {
        AvailablePlugins = AgentPluginManager.GetAllPluginDefinitions();
        FilterPlugins();
    }

    private void FilterPlugins()
    {
        FilteredPlugins = [
            .. AvailablePlugins.Where(
                    plugin =>
                        MatchesEnabledFilter(plugin) &&
                        (string.IsNullOrEmpty(SearchText) ||
                         plugin.DisplayName.Localize(StringLocalizerFactory).Value.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                         (plugin.Description?.Localize(StringLocalizerFactory).Value ?? string.Empty).Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                )
                .OrderBy(plugin => plugin.DisplayOrder)
                .ThenBy(plugin => plugin.DisplayName.Localize(StringLocalizerFactory).Value, StringComparer.CurrentCulture)
        ];
    }

    private bool MatchesEnabledFilter(AgentPluginDefinition plugin)
    {
        if (_enabledFilter == ListFilter.All)
        {
            return true;
        }

        var isEnabled = Agent.Plugins.FirstOrDefault(p => p.PluginName == plugin.Name)?.IsEnabled ?? false;
        return _enabledFilter == ListFilter.Active ? isEnabled : !isEnabled;
    }

    private void OnEnabledFilterChanged(ListFilter value)
    {
        _enabledFilter = value;
        FilterPlugins();
    }

    private void OnSearchTextChanged(string value)
    {
        SearchText = value;
        FilterPlugins();
    }

    private void ClearFilters()
    {
        SearchText = "";
        _enabledFilter = ListFilter.All;
        FilterPlugins();
    }

    private AgentPluginUpsertDto GetPluginData(string pluginName)
    {
        return Agent.Plugins.First(p => p.PluginName == pluginName);
    }
}