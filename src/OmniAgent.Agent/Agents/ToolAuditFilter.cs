using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OmniAgent.Agents;

namespace OmniAgent.Agent.Agents;

public class ToolAuditFilter : IAutoFunctionInvocationFilter
{
    private readonly IAgentLogAppService _agentLogAppService;
    private readonly Guid _agentId;

    public ToolAuditFilter(IAgentLogAppService agentLogAppService, Guid agentId)
    {
        _agentLogAppService = agentLogAppService;
        _agentId = agentId;
    }

    public async Task OnAutoFunctionInvocationAsync(
        AutoFunctionInvocationContext context,
        Func<AutoFunctionInvocationContext, Task> next)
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
            // Arguments are left out on purpose: they can carry secrets and personal data.
            await WriteAsync(
                $"{AgentLogAuditPrefix.Value} Tool {context.Function.PluginName}.{context.Function.Name} " +
                $"{(succeeded ? "succeeded" : "failed")} in {stopwatch.ElapsedMilliseconds} ms");
        }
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