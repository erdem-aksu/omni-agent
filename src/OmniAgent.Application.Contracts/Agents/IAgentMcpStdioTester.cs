using System;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

/// <summary>
/// Runs a stdio MCP server test on the machine of the agent's worker.
/// Hosts without a connection to the workers do not register an implementation.
/// </summary>
public interface IAgentMcpStdioTester
{
    /// <returns>Null when the agent's worker is not connected.</returns>
    Task<McpServerTestResultDto?> TestAsync(Guid agentId, McpStdioTestDto input);
}