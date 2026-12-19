using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.SemanticKernel;

/// <summary>
/// Holds back the tool calls listed in the kernel data until an approver decides.
/// </summary>
public class ToolApprovalFilter : IFunctionInvocationFilter
{
    public const string RequiredFunctionsKey = "ApprovalRequiredFunctions";

    private const int TimeoutSeconds = 300;
    private const int MaxArgumentsLength = 3000;
    private const int MaxCommandLineLength = 2000;

    private readonly IAgentApprovalGate _approvalGate;

    public ToolApprovalFilter(IAgentApprovalGate approvalGate)
    {
        _approvalGate = approvalGate;
    }

    public static string GetKey(KernelFunction function) => $"{function.PluginName}.{function.Name}";

    // Without annotations MCP treats a tool as one that may change or delete data.
    public static bool RequiresApproval(McpToolApprovalMode mode, bool? readOnlyHint, bool? destructiveHint) =>
        mode switch
        {
            McpToolApprovalMode.Always => true,
            McpToolApprovalMode.Destructive => readOnlyHint != true && destructiveHint != false,
            _ => false
        };

    public static ISet<string> GetRequiredFunctions(Kernel kernel)
    {
        if (kernel.Data.TryGetValue(RequiredFunctionsKey, out var value) && value is ISet<string> functions)
        {
            return functions;
        }

        var created = new HashSet<string>();
        kernel.Data[RequiredFunctionsKey] = created;

        return created;
    }

    public static bool IsApprovalRequired(Kernel kernel, KernelFunction function) =>
        kernel.Data.TryGetValue(RequiredFunctionsKey, out var value)
        && value is ISet<string> functions
        && functions.Contains(GetKey(function));

    public async Task OnFunctionInvocationAsync(
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, Task> next)
    {
        if (IsApprovalRequired(context.Kernel, context.Function))
        {
            var action = $"Call tool '{GetKey(context.Function)}' with {Describe(context.Function, context.Arguments)}";
            var plugin = FindPlugin(context.Kernel, context.Function);

            if (plugin != null)
            {
                await _approvalGate.EnsureApprovedAsync(plugin.Configuration, action, plugin.Definition.Name);
            }
            else
            {
                await _approvalGate.EnsureApprovedAsync(action, context.Function.PluginName, TimeoutSeconds);
            }
        }

        await next(context);
    }

    private static BaseAgentPlugin? FindPlugin(Kernel kernel, KernelFunction function) =>
        kernel.Data.TryGetValue("Plugins", out var value) && value is IEnumerable<IAgentKernelPlugin> plugins
            ? plugins.OfType<BaseAgentPlugin>().FirstOrDefault(x => x.Definition.Name == function.PluginName)
            : null;

    private static string Describe(KernelFunction function, KernelArguments? arguments)
    {
        var commandLineNames = function.GetCommandLineArguments();
        var commandLine = new KernelArguments();
        var others = new KernelArguments();

        foreach (var (name, value) in arguments ?? [])
        {
            (commandLineNames.Contains(name) ? commandLine : others)[name] = value;
        }

        var otherSummary = ChatActivityReporter.SummarizeArguments(others, MaxArgumentsLength);
        var commandLineSummary = ChatActivityReporter.SummarizeArguments(commandLine, MaxCommandLineLength);

        var description = otherSummary.Length > 0
            ? otherSummary
            : commandLineSummary.Length > 0 ? "no other arguments" : "no arguments";

        return commandLineSummary.Length > 0
            ? $"{description}\nCommand-line arguments: {commandLineSummary}"
            : description;
    }
}