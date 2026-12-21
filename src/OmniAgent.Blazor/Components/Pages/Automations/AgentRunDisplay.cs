using System;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public static class AgentRunDisplay
{
    public static Guid? GetParentRunId(AgentRunDto run) =>
        run.TriggerEventData.TryGetValue(AgentRunTriggerKeys.ParentRunId, out var value) && Guid.TryParse(value, out var parentRunId)
            ? parentRunId
            : null;

    public static string FormatDuration(TimeSpan? value) =>
        value switch
        {
            null => "-",
            { TotalSeconds: < 1 } => $"{value.Value.TotalMilliseconds:0} ms",
            { TotalMinutes: < 1 } => $"{value.Value.TotalSeconds:0.#} s",
            _ => value.Value.ToString(value.Value.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss")
        };

    public static string GetBadgeClass(AgentRunStatus status) =>
        status switch
        {
            AgentRunStatus.Completed => "oa-badge-success",
            AgentRunStatus.Running => "oa-badge-info",
            AgentRunStatus.Cancelled => "oa-badge-light",
            AgentRunStatus.TimedOut or AgentRunStatus.BudgetExceeded => "oa-badge-warning",
            _ => "oa-badge-danger"
        };

    public static string GetBadgeClass(AgentStepStatus status) =>
        status switch
        {
            AgentStepStatus.Completed => "oa-badge-success",
            AgentStepStatus.InProgress => "oa-badge-info",
            AgentStepStatus.Failed => "oa-badge-danger",
            _ => "oa-badge-light"
        };

    public static string GetBadgeClass(AutomationRunStatus status) =>
        status switch
        {
            AutomationRunStatus.Completed => "oa-badge-success",
            AutomationRunStatus.Running => "oa-badge-info",
            AutomationRunStatus.Waiting => "oa-badge-warning",
            AutomationRunStatus.Cancelled => "oa-badge-light",
            _ => "oa-badge-danger"
        };

    public static string GetBadgeClass(AutomationStepStatus status) =>
        status switch
        {
            AutomationStepStatus.Completed => "oa-badge-success",
            AutomationStepStatus.Dispatched or AutomationStepStatus.Running => "oa-badge-info",
            AutomationStepStatus.Waiting => "oa-badge-warning",
            AutomationStepStatus.Failed => "oa-badge-danger",
            _ => "oa-badge-light"
        };

    public static string GetBadgeClass(AutomationToolCallDecision decision) =>
        decision switch
        {
            AutomationToolCallDecision.DeniedByPolicy or AutomationToolCallDecision.Rejected => "oa-badge-danger",
            AutomationToolCallDecision.Approved => "oa-badge-success",
            _ => "oa-badge-light"
        };
}