using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OmniAgent.Agents.Execution;
using OmniAgent.DataMasking;
using OmniAgent.Extensions;

namespace OmniAgent.Agents;

public static partial class AgentRunReport
{
    public static AgentRunDto CreateStarted(AutomationExecutionContext context) =>
        new()
        {
            Id = context.RunId,
            AutomationId = context.Automation.Id,
            AutomationName = context.Automation.Name,
            TriggerType = context.Automation.Type,
            TriggerEventName = context.GlobalContext.GetValueOrDefaultAs<string?>("EventName"),
            TriggerEventData = SanitizeTrigger(
                context.GlobalContext.GetValueOrDefaultAs("EventData", new Dictionary<string, string?>())
                    .Select(x => (x.Key, x.Value))
            ),
            TriggerParameters = SanitizeTrigger(context.UserContext.Select(x => (x.Key, x.Value?.ToString()))),
            StartTime = context.ExecutionStartTime,
            Status = AgentRunStatus.Running,
            IsDryRun = context.IsDryRun
        };

    public static AgentRunDto CreateFinished(AutomationExecutionContext context, AutomationExecutionResult result)
    {
        var run = CreateStarted(context);
        var tracker = context.RunTracker;
        var toolCalls = tracker?.ToolCalls.ToLookup(x => x.StepOrder);

        run.Status = result.Status;
        run.EndTime = result.EndTime;
        run.Duration = result.TotalDuration;
        run.ErrorMessage = SensitiveDataMasker.MaskDefault(result.ErrorMessage).Truncate(AgentRunLimits.MaxErrorLength);
        run.TokensUsed = tracker?.Tokens;
        run.ModelRequestCount = tracker?.ModelRequestCount ?? 0;
        run.ToolCallCount = tracker?.ToolCallCount ?? 0;
        run.Steps = (context.CurrentStepIndex > 0
                ? context.Automation.Steps.Where(x => x.Order == context.CurrentStepIndex)
                : context.Automation.Steps.Where(x => context.StepResults.ContainsKey(x.Order)))
            .OrderBy(x => x.Order)
            .Select(
                step =>
                {
                    context.StepResults.TryGetValue(step.Order, out var stepResult);

                    return new AgentStepRunDto
                    {
                        Order = step.Order,
                        Name = step.Name,
                        Status = GetStepStatus(stepResult),
                        StartTime = step.StartTime,
                        EndTime = step.EndTime,
                        Duration = stepResult?.Duration,
                        ErrorMessage = SensitiveDataMasker.MaskDefault(stepResult?.ErrorMessage).Truncate(AgentRunLimits.MaxErrorLength),
                        RetryCount = stepResult?.RetryCount ?? 0,
                        SideEffectCompleted = stepResult?.SideEffectCompleted ?? false,
                        OutputSummary = CreateOutputSummary(stepResult),
                        ToolCalls = toolCalls?[step.Order]
                            .Select(
                                call => new AutomationToolCallDto
                                {
                                    PluginName = call.PluginName,
                                    FunctionName = call.FunctionName,
                                    StartTime = call.StartTime,
                                    Duration = call.Duration,
                                    Success = call.Success,
                                    ErrorMessage = call.ErrorMessage,
                                    ArgumentsSummary = call.ArgumentsSummary,
                                    ResultSummary = call.ResultSummary,
                                    Decision = call.Decision
                                }
                            )
                            .ToList() ?? []
                    };
                }
            )
            .ToList();

        return run;
    }

    private static AgentStepStatus GetStepStatus(StepExecutionResult? stepResult) => stepResult switch
    {
        null => AgentStepStatus.Pending,
        { Skipped: true } => AgentStepStatus.Skipped,
        { Success: true } => AgentStepStatus.Completed,
        _ => AgentStepStatus.Failed
    };

    private static string? CreateOutputSummary(StepExecutionResult? stepResult)
    {
        if (stepResult == null)
        {
            return null;
        }

        var summary = SensitiveDataMasker.MaskDefault(stepResult.Result);

        if (stepResult.ChildRunIds.Count == 0)
        {
            return summary.Truncate(AgentRunLimits.MaxOutputSummaryLength);
        }

        var runIds = $"Target run(s): {string.Join(", ", stepResult.ChildRunIds)}"
            .Truncate(AgentRunLimits.MaxOutputSummaryLength)!;
        var prefixLength = Math.Max(AgentRunLimits.MaxOutputSummaryLength - runIds.Length - 1, 0);
        var prefix = prefixLength == 0 ? null : summary.Truncate(prefixLength);

        return string.IsNullOrWhiteSpace(prefix) ? runIds : $"{prefix}\n{runIds}";
    }

    // A re-run replays the stored trigger, so an entry is either kept intact or left out:
    // secret-like keys and values that contain a credential are dropped instead of being masked.
    private static Dictionary<string, string?> SanitizeTrigger(IEnumerable<(string Key, string? Value)> values) =>
        values
            .Where(x => !SensitiveKeyRegex().IsMatch(x.Key))
            .Where(x => x.Value == null || SensitiveDataMasker.MaskDefault(x.Value) == x.Value)
            .Take(AgentRunLimits.MaxTriggerEntries)
            .ToDictionary(
                x => x.Key.Truncate(AgentRunLimits.MaxNameLength)!,
                x => x.Value.Truncate(AgentRunLimits.MaxTriggerValueLength)
            );

    [GeneratedRegex("token|secret|password|api[-_]?key|authorization|credential", RegexOptions.IgnoreCase)]
    private static partial Regex SensitiveKeyRegex();
}