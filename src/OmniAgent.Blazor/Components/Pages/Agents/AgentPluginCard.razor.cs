using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentPluginCard
{
    [Inject]
    private IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    [Inject]
    private IAgentPluginAppService AgentPluginAppService { get; set; } = null!;

    [Inject]
    private AgentPluginToolCatalog ToolCatalog { get; set; } = null!;

    [Parameter, EditorRequired]
    public AgentPluginDefinition PluginDefinition { get; set; }

    [Parameter, EditorRequired]
    public AgentPluginUpsertDto PluginData { get; set; }

    [Parameter]
    public bool IsLocked { get; set; }

    [Parameter]
    public string? LockReason { get; set; }

    [Parameter]
    public bool IsExpanded { get; set; }

    [Parameter]
    public EventCallback<bool> ExpandedChanged { get; set; }

    private readonly string _elementId = $"plugin-card-{Guid.NewGuid():N}";

    private bool _scrolledIntoView;

    private bool _scrollToTools;

    private bool _showConfig;

    private bool _showTools;

    private List<AgentPluginToolInfo> _tools = [];

    private AgentPluginConfigurationDictionary? _editingConfiguration;

    private bool HasFormContent =>
        PluginDefinition.UiActionDefinitions.Count > 0
        || PluginDefinition.FieldDefinitions.Any(f => !f.IsHiddenToClients && !f.IsInternal);

    private AgentPluginConfigurationValidator Validator { get; set; } = null!;

    private EditContext _editContext = null!;

    protected override void OnParametersSet()
    {
        if (!IsExpanded)
        {
            _scrolledIntoView = false;
        }

        foreach (var field in PluginDefinition.FieldDefinitions)
        {
            if (!PluginData.Configuration.ContainsKey(field.Name))
            {
                PluginData.Configuration[field.Name] = field.DefaultValue;
            }
        }

        PluginData.Configuration.RemoveAll(field => PluginDefinition.FieldDefinitions.All(f => f.Name != field.Key));

        PluginData.Configuration.NormalizeValuesType(PluginDefinition.FieldDefinitions);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsExpanded && !_scrolledIntoView)
        {
            _scrolledIntoView = true;

            try
            {
                var targetId = _scrollToTools ? $"tools-{_elementId}" : _elementId;
                await JSRuntime.InvokeVoidAsync("eval", $"document.getElementById('{targetId}')?.scrollIntoView({{behavior:'smooth',block:'start'}})");
            }
            catch
            {
                // ignore
            }
        }
    }

    private void ToggleEnabledClick(MouseEventArgs _args)
    {
        if (IsLocked && !PluginData.IsEnabled)
        {
            return;
        }

        PluginData.IsEnabled = !PluginData.IsEnabled;
    }

    private async Task ToggleCardClick(MouseEventArgs _args)
    {
        _scrollToTools = false;

        if (!IsExpanded)
        {
            await ExpandConfigureAsync();
            _showConfig = true;
            _showTools = true;
            _scrolledIntoView = false;
            await ExpandedChanged.InvokeAsync(true);
            return;
        }

        await CollapseConfigure();
    }

    private void ToggleToolsClick(MouseEventArgs _args)
    {
        _showTools = !_showTools;
        _scrollToTools = true;

        if (_showTools)
        {
            _scrolledIntoView = false;
        }
    }

    private async Task ExpandConfigureAsync()
    {
        _editingConfiguration = ObjectMapper.Map<AgentPluginConfigurationDictionary, AgentPluginConfigurationDictionary>(PluginData.Configuration);
        Validator = new AgentPluginConfigurationValidator(LazyServiceProvider, PluginDefinition, PluginData.IsEnabled, PluginData.Id == null);
        _editContext = new EditContext(_editingConfiguration);
        _tools = await ToolCatalog.GetToolsAsync(PluginDefinition.Name, _editingConfiguration);
    }

    private async Task CollapseConfigure()
    {
        _editingConfiguration = null;
        _showConfig = false;
        _showTools = false;
        await ExpandedChanged.InvokeAsync(false);
    }

    private Task CancelConfigureClick(MouseEventArgs _args) => CollapseConfigure();

    private async Task SaveConfigureClick(MouseEventArgs _args)
    {
        if (_editingConfiguration == null || !await _editContext.ValidateAsync())
        {
            return;
        }

        PluginData.Configuration = ObjectMapper.Map<AgentPluginConfigurationDictionary, AgentPluginConfigurationDictionary>(_editingConfiguration);
        await CollapseConfigure();
        await InvokeAsync(StateHasChanged);
    }

    private bool IsToolApprovalRequired(AgentPluginToolInfo tool) =>
        AgentPluginToolApproval.IsRequired(_editingConfiguration!, tool.Name, tool.RequiresApprovalByDefault);

    private void SetToolsApproval(IEnumerable<AgentPluginToolInfo> tools, bool required)
    {
        var approvals = new Dictionary<string, bool>(
            _editingConfiguration!.GetValueOrDefaultAs<Dictionary<string, bool>>(AgentPluginToolApproval.ConfigurationKey) ?? []
        );

        foreach (var tool in tools)
        {
            if (required == tool.RequiresApprovalByDefault)
            {
                approvals.Remove(tool.Name);
            }
            else
            {
                approvals[tool.Name] = required;
            }
        }

        _editingConfiguration.SetValue(AgentPluginToolApproval.ConfigurationKey, approvals);
    }

    private string GetToolDisplayName(AgentPluginToolInfo tool) =>
        Localize($"Plugin.{PluginDefinition.Name}.{tool.Name}") ?? tool.Name;

    private string GetToolDescription(AgentPluginToolInfo tool) =>
        Localize($"Plugin.{PluginDefinition.Name}.{tool.Name}Description") ?? tool.Description;

    private string? Localize(string key) =>
        L[key] is { ResourceNotFound: false } value ? value.Value : null;

    private TimeSpan? GetTimeConfigValue(AgentPluginFieldDefinition field) =>
        _editingConfiguration!.GetValueOrDefaultAs<DateTime?>(field.Name)?.TimeOfDay;

    private EventCallback<DateTime?> DateConfigFieldChanged(AgentPluginFieldDefinition field) =>
        EventCallback.Factory.Create<DateTime?>(this, o => _editingConfiguration!.SetValue(field.Name, o));

    private EventCallback<TimeSpan?> TimeConfigFieldChanged(AgentPluginFieldDefinition field) =>
        EventCallback.Factory.Create<TimeSpan?>(this, o => _editingConfiguration!.SetValue(field.Name, o.HasValue ? DateTime.Today.Add(o.Value) : (DateTime?)null));

    private EventCallback<bool> BoolConfigFieldChanged(AgentPluginFieldDefinition field) =>
        EventCallback.Factory.Create<bool>(this, o => _editingConfiguration!.SetValue(field.Name, o));

    private EventCallback<decimal?> NumberConfigFieldChanged(AgentPluginFieldDefinition field) =>
        EventCallback.Factory.Create<decimal?>(this, o => _editingConfiguration!.SetValue(field.Name, o, field.ValueType));

    private List<string> GetSelectedValues(AgentPluginFieldDefinition field) =>
        _editingConfiguration!.GetValueOrDefaultAs<List<string>>(field.Name) ?? [];

    private void MultipleValuesChanged(List<string>? values, AgentPluginFieldDefinition field) =>
        _editingConfiguration!.SetValue(field.Name, values ?? []);

    private async Task OpenUiActionUrl(AgentPluginUiActionDefinition action)
    {
        using var loading = AppStateManager.SetLoading();

        try
        {
            var url = await AgentPluginAppService.GetPluginRedirectUrlAsync(
                new ExecutePluginUiActionDto
                {
                    PluginId = PluginData.Id,
                    PluginName = PluginDefinition.Name,
                    ActionName = action.Name ?? string.Empty,
                    Configuration = _editingConfiguration!
                }
            );

            if (string.IsNullOrEmpty(url))
            {
                throw new UserFriendlyException(L["FailedToRequestRedirectUrl"]);
            }

            await JSRuntime.InvokeVoidAsync("open", url, "_blank");
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task ExecuteUiAction(AgentPluginUiActionDefinition action)
    {
        using var loading = AppStateManager.SetLoading();

        try
        {
            var result = await AgentPluginAppService.ExecutePluginUiActionAsync(
                new ExecutePluginUiActionDto
                {
                    PluginId = PluginData.Id,
                    PluginName = PluginDefinition.Name,
                    ActionName = action.Name!,
                    Configuration = _editingConfiguration!
                }
            );

            foreach (var kvp in result.Configuration)
            {
                _editingConfiguration![kvp.Key] = kvp.Value;
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                await Notify.Info(result.Message);
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }
}