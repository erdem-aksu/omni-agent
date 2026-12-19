using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.DataMasking;

namespace OmniAgent.Agent.Agents;

public class ToolAuditFilter : IFunctionInvocationFilter
{
    private const int MaxArgumentsLength = 500;

    private readonly IAgentLogAppService _agentLogAppService;
    private readonly Guid _agentId;

    public ToolAuditFilter(IAgentLogAppService agentLogAppService, Guid agentId)
    {
        _agentLogAppService = agentLogAppService;
        _agentId = agentId;
    }

    public async Task OnFunctionInvocationAsync(
        FunctionInvocationContext context,
        Func<FunctionInvocationContext, Task> next)
    {
        var stopwatch = Stopwatch.StartNew();
        var succeeded = false;

        try
        {
            await next(context);
            succeeded = true;
        }
        finally
        {
            await WriteAsync(
                $"{AgentLogAuditPrefix.Value} Tool {context.Function.PluginName}.{context.Function.Name} " +
                $"{(succeeded ? "succeeded" : "failed")} in {stopwatch.ElapsedMilliseconds} ms{DescribeOrigin()}"
                + DescribeArguments(context.Arguments));
        }
    }

    private static string DescribeOrigin()
    {
        var automation = AutomationRunContext.CurrentAutomationId is { } automationId ? $", automation {automationId}" : string.Empty;
        var run = ChatExecutionContext.Current is { } chat ? $", run {chat.CorrelationId}" : string.Empty;

        return automation + run;
    }

    // The summary is masked and shortened; the hash lets the full arguments be matched against another record.
    private static string DescribeArguments(KernelArguments? arguments)
    {
        if (arguments == null || arguments.Count == 0)
        {
            return string.Empty;
        }

        var json = JsonSerializer.Serialize(arguments.ToDictionary(x => x.Key, x => x.Value?.ToString()));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16];
        var summary = SensitiveDataMasker.Mask(
            ChatActivityReporter.SummarizeArguments(arguments, MaxArgumentsLength),
            SensitiveDataMasker.DefaultCategories);

        return $", arguments {summary} (sha256 {hash})";
    }

    private async Task WriteAsync(string message)
    {
        try
        {
            await _agentLogAppService.CreateAgentLogForClientAsync(
                new AgentLogUpsertDto { AgentId = _agentId, Message = message });
        }
        catch
        {
            // ignore
        }
    }
}