using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Extensions;
using OmniAgent.Permissions;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentToolPoliciesTab
{
    [Parameter, EditorRequired]
    public AgentUpsertDto Agent { get; set; } = null!;

    private string _searchText = "";

    private ListFilter _filter = ListFilter.All;

    private int _page;

    private int _pageSize = 10;

    private bool _canApprove;

    private bool IsFiltered => _searchText.Length > 0 || _filter != ListFilter.All;

    protected override async Task OnInitializedAsync() =>
        _canApprove = await IsGrantedAsync(OmniAgentPermissions.Agents.Approve);

    private static string GetEffectBadgeClass(ToolPolicyEffect effect) =>
        effect switch
        {
            ToolPolicyEffect.Allow => "oa-badge-warning",
            ToolPolicyEffect.Deny => "oa-badge-danger",
            _ => "oa-badge-success"
        };

    private static string GetToolName(AgentToolPolicyRule rule) => $"{rule.PluginName}.{rule.FunctionName}";

    private static string GetTitle(AgentToolPolicyRule rule) =>
        string.IsNullOrWhiteSpace(rule.Name) ? GetToolName(rule) : rule.Name;

    private string DescribeCondition(ToolPolicyArgumentCondition condition) =>
        $"{condition.ArgumentName} {condition.Operator.GetLocalizedName(L)} {condition.Value}";

    private string DescribeRunUsage(ToolPolicyRunUsageCondition usage) =>
        string.Join(
            ", ",
            new[]
            {
                usage.MinToolCalls is { } calls ? $"{L["ToolPolicyMinToolCalls"]} ≥ {calls}" : null,
                usage.MinTokens is { } tokens ? $"{L["ToolPolicyMinTokens"]} ≥ {tokens}" : null
            }.Where(x => x != null)
        );

    private string DescribeWindow(ToolPolicyTimeWindow window)
    {
        var culture = CultureInfo.CurrentCulture;
        var days = window.Days.Count == 0
            ? L["ToolPolicyEveryDay"].Value
            : string.Join(", ", window.Days.Order().Select(x => culture.DateTimeFormat.GetAbbreviatedDayName(x)));
        var start = window.StartTime ?? TimeSpan.Zero;
        var end = window.EndTime ?? TimeSpan.FromDays(1);

        return $"{days} {start:hh\\:mm}-{end:hh\\:mm} {window.TimeZoneId ?? "UTC"}";
    }

    private List<AgentToolPolicyRule> GetFilteredRules() =>
        Agent.ToolPolicies
            .Where(
                x => (_filter == ListFilter.All || x.IsEnabled == (_filter == ListFilter.Active))
                     && (string.IsNullOrEmpty(_searchText)
                         || $"{x.Name} {GetToolName(x)}".Contains(_searchText, StringComparison.CurrentCultureIgnoreCase))
            )
            .ToList();

    private void OnSearchChanged(string value)
    {
        _searchText = value;
        _page = 0;
    }

    private void OnFilterChanged(ListFilter value)
    {
        _filter = value;
        _page = 0;
    }

    private void ClearFilters()
    {
        _searchText = "";
        _filter = ListFilter.All;
        _page = 0;
    }

    private void OnPageSizeChanged(int pageSize)
    {
        _pageSize = pageSize;
        _page = 0;
    }

    private void ToggleEnabled(AgentToolPolicyRule rule, bool value)
    {
        if (value && rule.Effect == ToolPolicyEffect.Allow && !_canApprove)
        {
            return;
        }

        rule.IsEnabled = value;
    }

    private void MoveUp(AgentToolPolicyRule rule) => Move(rule, -1);

    private void MoveDown(AgentToolPolicyRule rule) => Move(rule, 1);

    private void Move(AgentToolPolicyRule rule, int offset)
    {
        var index = Agent.ToolPolicies.IndexOf(rule);
        var target = index + offset;

        if (target < 0 || target >= Agent.ToolPolicies.Count)
        {
            return;
        }

        Agent.ToolPolicies.RemoveAt(index);
        Agent.ToolPolicies.Insert(target, rule);
    }

    private Task AddRuleClick(MouseEventArgs _args) => OpenUpsertModal();

    private async Task OpenUpsertModal(AgentToolPolicyRule? rule = null)
    {
        var ruleToEdit = rule != null
            ? ObjectMapper.Map<AgentToolPolicyRule, AgentToolPolicyRule>(rule)
            : new AgentToolPolicyRule { Id = Guid.NewGuid() };

        var result = await AppDialogService.OpenAsync<AgentToolPolicyUpsertModal>(
            rule == null ? L["AddToolPolicy"] : $"{L["EditToolPolicy"]} - {GetTitle(rule)}",
            new Dictionary<string, object?>
            {
                { nameof(AgentToolPolicyUpsertModal.EditingEntity), ruleToEdit },
                { nameof(AgentToolPolicyUpsertModal.Agent), Agent },
                { nameof(AgentToolPolicyUpsertModal.CanApprove), _canApprove }
            },
            options: new DialogOptions
            {
                MaxWidth = MaxWidth.Small,
                FullWidth = true
            }
        );

        if (result is not AgentToolPolicyRule updated)
        {
            return;
        }

        if (rule == null)
        {
            Agent.ToolPolicies.Add(updated);
        }
        else
        {
            Agent.ToolPolicies[Agent.ToolPolicies.IndexOf(rule)] = updated;
        }
    }

    private async Task DeleteRule(AgentToolPolicyRule rule)
    {
        if (await Message.Confirm(L["DeleteConfirmationMessage", GetTitle(rule)]))
        {
            Agent.ToolPolicies.Remove(rule);
        }
    }
}