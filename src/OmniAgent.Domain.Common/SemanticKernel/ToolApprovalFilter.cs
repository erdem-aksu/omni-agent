using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.SemanticKernel;

/// <summary>
/// Holds back the tool calls listed in the kernel data until an approver decides.
/// </summary>
public class ToolApprovalFilter : IAutoFunctionInvocationFilter
{
    public const string RequiredFunctionsKey = "ApprovalRequiredFunctions";

    private const int TimeoutSeconds = 300;
    private const int MaxArgumentsLength = 1000;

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

    public static bool IsApprovalRequired(Kernel kernel, KernelFunction function) =>
        kernel.Data.TryGetValue(RequiredFunctionsKey, out var value)
        && value is ISet<string> functions
        && functions.Contains(GetKey(function));

    public async Task OnAutoFunctionInvocationAsync(
        AutoFunctionInvocationContext context,
        Func<AutoFunctionInvocationContext, Task> next)
    {
        if (IsApprovalRequired(context.Kernel, context.Function))
        {
            await _approvalGate.EnsureApprovedAsync(
                $"Call tool '{GetKey(context.Function)}' with {FormatArguments(context.Arguments)}",
                context.Function.PluginName,
                TimeoutSeconds
            );
        }

        await next(context);
    }

    private static string FormatArguments(KernelArguments? arguments)
    {
        if (arguments == null || arguments.Count == 0)
        {
            return "no arguments";
        }

        var json = JsonSerializer.Serialize(arguments.ToDictionary(x => x.Key, x => x.Value?.ToString()));

        return json.Length <= MaxArgumentsLength ? json : $"{json[..MaxArgumentsLength]}...";
    }
}