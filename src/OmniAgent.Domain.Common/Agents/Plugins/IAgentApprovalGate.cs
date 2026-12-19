using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentApprovalGate
{
    Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName);

    /// <summary>
    /// For actions without approval settings of their own, such as MCP tool calls.
    /// </summary>
    Task EnsureApprovedAsync(string action, string? pluginName, int timeoutSeconds);

    Task<string?> EnsureAnsweredAsync(string action, string? pluginName, int timeoutSeconds);
}