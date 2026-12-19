using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;

namespace OmniAgent.SemanticKernel;

/// <summary>
/// Holds back the tool calls listed in the kernel data until an approver decides.
/// The first matching tool policy rule in the kernel data overrides that list.
/// </summary>
public class ToolApprovalFilter : IFunctionInvocationFilter
{
    public const string RequiredFunctionsKey = "ApprovalRequiredFunctions";

    public const string PolicyRulesKey = "ToolPolicyRules";

    private const int TimeoutSeconds = 300;
    private const int MaxArgumentsLength = 3000;
    private const int MaxCommandLineLength = 2000;

    private readonly IAgentApprovalGate _approvalGate;
    private readonly IToolPolicyAuditor? _auditor;
    private readonly TimeProvider _timeProvider;

    public ToolApprovalFilter(
        IAgentApprovalGate approvalGate,
        IToolPolicyAuditor? auditor = null,
        TimeProvider? timeProvider = null)
    {
        _approvalGate = approvalGate;
        _auditor = auditor;
        _timeProvider = timeProvider ?? TimeProvider.System;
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
        var key = GetKey(context.Function);
        var required = IsApprovalRequired(context.Kernel, context.Function);
        var match = FindPolicy(context);

        switch (match?.Rule.Effect)
        {
            case ToolPolicyEffect.Deny:
                AutomationRunContext.SetToolDecision(AutomationToolCallDecision.DeniedByPolicy);
                await AuditAsync(context.Kernel, $"Tool {key} denied by tool policy rule {match.Label}");

                throw new ArgumentException(
                    $"Tool '{key}' is blocked by tool policy rule {match.Label}. Do not retry this call; use a different approach or tell the user it is not permitted."
                );
            case ToolPolicyEffect.Allow:
                AutomationRunContext.SetToolDecision(AutomationToolCallDecision.AllowedByPolicy);

                if (required)
                {
                    await AuditAsync(
                        context.Kernel,
                        $"Tool {key} allowed without approval by tool policy rule {match.Label}"
                    );
                }

                required = false;
                break;
            case ToolPolicyEffect.RequireApproval:
                required = true;
                break;
        }

        if (required)
        {
            var action = $"Call tool '{GetKey(context.Function)}' with {Describe(context.Function, context.Arguments)}";
            var plugin = FindPlugin(context.Kernel, context.Function);

            try
            {
                if (plugin != null)
                {
                    await _approvalGate.EnsureApprovedAsync(plugin.Configuration, action, plugin.Definition.Name);
                }
                else
                {
                    await _approvalGate.EnsureApprovedAsync(action, context.Function.PluginName, TimeoutSeconds);
                }
            }
            catch
            {
                AutomationRunContext.SetToolDecision(AutomationToolCallDecision.Rejected);

                throw;
            }

            AutomationRunContext.SetToolDecision(AutomationToolCallDecision.Approved);
        }

        await next(context);
    }

    private ToolPolicyMatch? FindPolicy(FunctionInvocationContext context) =>
        context.Kernel.Data.TryGetValue(PolicyRulesKey, out var value) && value is IReadOnlyList<AgentToolPolicyRule> rules
            ? ToolPolicyEvaluator.Evaluate(
                rules,
                context.Function.PluginName ?? string.Empty,
                context.Function.Name,
                context.Arguments,
                _timeProvider.GetUtcNow(),
                AutomationRunContext.Tracker
            )
            : null;

    private async Task AuditAsync(Kernel kernel, string message)
    {
        if (_auditor != null && kernel.Data.TryGetValue("AgentId", out var value) && value is Guid agentId)
        {
            await _auditor.RecordAsync(agentId, $"{AgentLogAuditPrefix.Value} {message}");
        }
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