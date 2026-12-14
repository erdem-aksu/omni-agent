using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public class FileAgentApprovalGate : IAgentApprovalGate
{
    public static readonly FileAgentApprovalGate Instance = new();

    public Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName) =>
        LocalAccessGuard.EnsureApprovedAsync(configuration, action);
}