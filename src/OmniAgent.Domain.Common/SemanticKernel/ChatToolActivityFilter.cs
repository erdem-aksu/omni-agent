using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.SemanticKernel;

public class ChatToolActivityFilter : IAutoFunctionInvocationFilter
{
    public async Task OnAutoFunctionInvocationAsync(
        AutoFunctionInvocationContext context,
        Func<AutoFunctionInvocationContext, Task> next)
    {
        var sessionId = ChatExecutionContext.Current?.SessionId;
        var webChatPlugin = ChatActivityReporter.FindWebChatPlugin(context.Kernel);

        if (string.IsNullOrWhiteSpace(sessionId) || webChatPlugin == null)
        {
            await next(context);

            return;
        }

        var toolCallId = context.ToolCallId ?? Guid.NewGuid().ToString("N");
        var title = string.IsNullOrWhiteSpace(context.Function.PluginName)
            ? context.Function.Name
            : $"{context.Function.PluginName}.{context.Function.Name}";

        if (IsSelfReporting(context.Function))
        {
            // The plugin reports its own run, so the approval gets an entry of its own that ends with the decision.
            var approvalCallId = Guid.NewGuid().ToString("N");

            using (ChatApprovalNotifier.Begin(
                       approved => ChatActivityReporter.ReportAsync(
                           context.Kernel,
                           sessionId,
                           approvalCallId,
                           title,
                           null,
                           approved switch
                           {
                               null => ChatActivityReporter.StatusAwaitingApproval,
                               true => ChatActivityReporter.StatusSuccess,
                               false => ChatActivityReporter.StatusError
                           },
                           null,
                           null)))
            {
                await next(context);
            }

            return;
        }

        var argumentsPreview = SummarizeArguments(context.Arguments);
        var stopwatch = Stopwatch.StartNew();

        Task ReportStatusAsync(string status)
        {
            // Restarted when the run begins, so the time spent waiting for the approver is not counted.
            if (status == ChatActivityReporter.StatusRunning)
            {
                stopwatch.Restart();
            }

            return ChatActivityReporter.ReportAsync(
                context.Kernel,
                sessionId,
                toolCallId,
                title,
                argumentsPreview,
                status,
                null,
                null);
        }

        using var approval = ChatApprovalNotifier.Begin(
            approved => approved switch
            {
                null => ReportStatusAsync(ChatActivityReporter.StatusAwaitingApproval),
                true => ReportStatusAsync(ChatActivityReporter.StatusRunning),
                false => Task.CompletedTask
            });

        // A tool that needs approval is reported as running once it is approved.
        if (!ToolApprovalFilter.IsApprovalRequired(context.Kernel, context.Function))
        {
            await ReportStatusAsync(ChatActivityReporter.StatusRunning);
        }

        try
        {
            await next(context);
            stopwatch.Stop();

            var result = FunctionCallsProcessor.ProcessFunctionResult(context.Result.GetValue<object>() ?? string.Empty);

            await ChatActivityReporter.ReportAsync(
                context.Kernel,
                sessionId,
                toolCallId,
                title,
                argumentsPreview,
                ChatActivityReporter.StatusSuccess,
                result,
                stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            await ChatActivityReporter.ReportAsync(
                context.Kernel,
                sessionId,
                toolCallId,
                title,
                argumentsPreview,
                ChatActivityReporter.StatusError,
                ex.Message,
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }

    private static bool IsSelfReporting(KernelFunction function) =>
        function.PluginName is "WebChat" or "ExternalAgent" or "Process";

    private static string SummarizeArguments(KernelArguments? arguments)
    {
        if (arguments == null)
        {
            return string.Empty;
        }

        try
        {
            var values = arguments.ToDictionary(x => x.Key, x => x.Value?.ToString());

            return ChatActivityReporter.Truncate(JsonSerializer.Serialize(values), 600);
        }
        catch
        {
            return string.Join(", ", arguments.Select(x => $"{x.Key}={x.Value}"));
        }
    }
}