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

        if (string.IsNullOrWhiteSpace(sessionId) || webChatPlugin == null || IsSelfReporting(context.Function))
        {
            await next(context);

            return;
        }

        var toolCallId = context.ToolCallId ?? Guid.NewGuid().ToString("N");
        var title = string.IsNullOrWhiteSpace(context.Function.PluginName)
            ? context.Function.Name
            : $"{context.Function.PluginName}.{context.Function.Name}";
        var argumentsPreview = SummarizeArguments(context.Arguments);
        var stopwatch = Stopwatch.StartNew();

        await ChatActivityReporter.ReportAsync(
            context.Kernel,
            sessionId,
            toolCallId,
            title,
            argumentsPreview,
            ChatActivityReporter.StatusRunning,
            null,
            null);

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

    private static bool IsSelfReporting(KernelFunction function)
    {
        var pluginName = function.PluginName;

        return pluginName is "WebChat" or "ExternalAgent" or "Process";
    }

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