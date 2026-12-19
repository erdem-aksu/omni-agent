using System;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public class FileAgentApprovalGate : IAgentApprovalGate
{
    public static readonly FileAgentApprovalGate Instance = new();

    public Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName) =>
        LocalAccessGuard.EnsureApprovedAsync(configuration, action);

    public Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds) =>
        throw new ArgumentException($"Access denied: approval is required, but this agent is not connected to a server: {action}");

    public Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds) =>
        throw new ArgumentException($"Access denied: a free-text answer is required, but this agent is not connected to a server: {action}");
}