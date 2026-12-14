using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using OmniAgent.Agents;
using OmniAgent.Blazor.Hubs;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Services;

[ExposeServices(typeof(IAgentMcpStdioTester))]
public class AgentHubMcpStdioTester : IAgentMcpStdioTester, ITransientDependency
{
    private readonly IHubContext<AgentHub> _hubContext;
    private readonly AgentConnectionManager _connectionManager;

    public AgentHubMcpStdioTester(IHubContext<AgentHub> hubContext, AgentConnectionManager connectionManager)
    {
        _hubContext = hubContext;
        _connectionManager = connectionManager;
    }

    public async Task<McpServerTestResultDto?> TestAsync(Guid agentId, McpStdioTestDto input)
    {
        var connectionId = _connectionManager.GetConnectionId(agentId);

        if (connectionId == null)
        {
            return null;
        }

        // The worker applies its own timeout; this one covers a busy or older worker.
        using var cancellation = new CancellationTokenSource(McpConnectionTester.DefaultTimeout + TimeSpan.FromSeconds(15));

        try
        {
            return await _hubContext.Clients.Client(connectionId)
                .InvokeAsync<McpServerTestResultDto>("TestMcpServer", input, cancellation.Token);
        }
        catch (Exception)
        {
            return new McpServerTestResultDto
            {
                Error = cancellation.IsCancellationRequested ? McpServerTestError.Timeout : McpServerTestError.ConnectionFailed,
                CheckedAt = DateTime.UtcNow
            };
        }
    }
}