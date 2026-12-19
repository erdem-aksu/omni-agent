using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Blazor.Components.Shared;
using Volo.Abp;
using Volo.Abp.Timing;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentToolPolicyUpsertModal
{
    [Inject]
    private IValidator<AgentToolPolicyRule> Validator { get; set; } = null!;

    [Inject]
    private AgentPluginToolCatalog ToolCatalog { get; set; } = null!;

    [Inject]
    private ITimezoneProvider TimezoneProvider { get; set; } = null!;

    [Parameter]
    public AgentToolPolicyRule EditingEntity { get; set; } = new();

    [Parameter]
    public AgentUpsertDto Agent { get; set; } = null!;

    [Parameter]
    public bool CanApprove { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private EditContext? _editContext;

    private List<AgentPluginToolInfo> _tools = [];

    private List<string> _pluginNames = [];

    private List<NameValue> _timeZones = [];

    private bool HasCondition
    {
        get => EditingEntity.Condition != null;
        set => EditingEntity.Condition = value ? new ToolPolicyArgumentCondition() : null;
    }

    private bool HasTimeWindow
    {
        get => EditingEntity.TimeWindow != null;
        set => EditingEntity.TimeWindow = value
            ? new ToolPolicyTimeWindow { TimeZoneId = UserTimeZone.TimeZoneId }
            : null;
    }

    private bool HasRunUsage
    {
        get => EditingEntity.RunUsage != null;
        set => EditingEntity.RunUsage = value ? new ToolPolicyRunUsageCondition { MinToolCalls = 10 } : null;
    }

    private IEnumerable<AgentPluginToolInfo> BypassedApprovalTools =>
        EditingEntity.Effect == ToolPolicyEffect.Allow
            ? _tools.Where(
                x => x.RequiresApprovalByDefault
                     && ToolPolicyEvaluator.IsWildcardMatch(EditingEntity.FunctionName, x.Name)
            )
            : [];

    protected override async Task OnInitializedAsync()
    {
        _editContext = new EditContext(EditingEntity);
        _timeZones = TimezoneProvider.GetIanaTimezones();
        _pluginNames =
        [
            .. Agent.Plugins.Where(x => x.IsEnabled).Select(x => x.PluginName),
            .. Agent.McpServers.Where(x => x.IsActive).Select(x => x.Name)
        ];

        await LoadToolsAsync();
    }

    private async Task LoadToolsAsync()
    {
        var isAgentPlugin = Agent.Plugins.Any(x => x.IsEnabled && x.PluginName == EditingEntity.PluginName);
        _tools = isAgentPlugin ? await ToolCatalog.GetToolsAsync(EditingEntity.PluginName) : [];
    }

    private Task<VirtualizedAutocompleteResult<string>> LoadPluginsAsync(VirtualizedAutocompleteRequest request, CancellationToken token) =>
        Task.FromResult(Page(["*", .. _pluginNames], request));

    private Task<VirtualizedAutocompleteResult<string>> LoadFunctionsAsync(VirtualizedAutocompleteRequest request, CancellationToken token) =>
        Task.FromResult(Page(["*", .. _tools.Select(x => x.Name)], request));

    private Task<VirtualizedAutocompleteResult<NameValue>> LoadTimeZonesAsync(VirtualizedAutocompleteRequest request, CancellationToken token)
    {
        var items = _timeZones
            .Where(x => string.IsNullOrWhiteSpace(request.SearchText) || x.Name.Contains(request.SearchText, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Task.FromResult(new VirtualizedAutocompleteResult<NameValue>([.. items.Skip(request.StartIndex).Take(request.Count)], items.Count));
    }

    private static VirtualizedAutocompleteResult<string> Page(IEnumerable<string> source, VirtualizedAutocompleteRequest request)
    {
        var items = source
            .Where(x => string.IsNullOrWhiteSpace(request.SearchText) || x.Contains(request.SearchText, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return new VirtualizedAutocompleteResult<string>([.. items.Skip(request.StartIndex).Take(request.Count)], items.Count);
    }

    private async Task OnPluginChanged(string? value)
    {
        EditingEntity.PluginName = string.IsNullOrWhiteSpace(value) ? "*" : value.Trim();
        EditingEntity.FunctionName = "*";
        await LoadToolsAsync();
    }

    private void OnFunctionChanged(string? value) =>
        EditingEntity.FunctionName = string.IsNullOrWhiteSpace(value) ? "*" : value.Trim();

    private void OnTimeZoneChanged(NameValue? value) => EditingEntity.TimeWindow!.TimeZoneId = value?.Name;

    private bool IsDaySelected(DayOfWeek day) => EditingEntity.TimeWindow!.Days.Contains(day);

    private void OnDayChanged(DayOfWeek day, bool selected)
    {
        var days = EditingEntity.TimeWindow!.Days;

        if (selected && !days.Contains(day))
        {
            days.Add(day);
        }
        else if (!selected)
        {
            days.Remove(day);
        }
    }

    private async Task SaveClick(MouseEventArgs _args)
    {
        if (!await _editContext!.ValidateAsync())
        {
            return;
        }

        MudDialog.Close(DialogResult.Ok<object?>(EditingEntity));
    }

    private void CancelButtonClick(MouseEventArgs _args) => MudDialog.Cancel();
}