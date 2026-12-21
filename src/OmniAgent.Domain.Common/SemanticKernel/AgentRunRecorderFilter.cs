using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.DataMasking;
using OmniAgent.Telemetry;
using Volo.Abp;

namespace OmniAgent.SemanticKernel;

/// <summary>
/// Records the tool calls of a running automation, counts them against its budget and traces them.
/// It must be added before the filters whose decisions it records.
/// </summary>
public class AgentRunRecorderFilter : IFunctionInvocationFilter
{
    public async Task OnFunctionInvocationAsync(
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, Task> next)
    {
        if (AgentRunContext.Tracker is not { } tracker)
        {
            await next(context);

            return;
        }

        var call = tracker.BeginToolCall(
            new AutomationToolCallRecord
            {
                PluginName = context.Function.PluginName ?? string.Empty,
                FunctionName = context.Function.Name,
                StepOrder = AgentRunContext.StepOrder ?? 0,
                ArgumentsSummary = SensitiveDataMasker.MaskDefault(
                    ChatActivityReporter.SummarizeArguments(context.Arguments, AgentRunLimits.MaxArgumentsSummaryLength)
                )
            }
        );

        using var activity = AutomationTelemetry.Source.StartActivity("automation.tool_call");
        activity?.SetTag("automation.tool.plugin", call.PluginName);
        activity?.SetTag("automation.tool.function", call.FunctionName);

        using var callScope = AgentRunContext.BeginToolCall(call);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await next(context);

            call.Success = true;
            call.ResultSummary = SensitiveDataMasker.MaskDefault(context.Result.GetValue<object>()?.ToString())
                .Truncate(AgentRunLimits.MaxResultSummaryLength);
        }
        catch (Exception ex)
        {
            call.ErrorMessage = SensitiveDataMasker.MaskDefault(ex.Message).Truncate(AgentRunLimits.MaxErrorLength);
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);

            throw;
        }
        finally
        {
            call.Duration = stopwatch.Elapsed;
            activity?.SetTag("automation.tool.decision", call.Decision.ToString());
        }
    }
}