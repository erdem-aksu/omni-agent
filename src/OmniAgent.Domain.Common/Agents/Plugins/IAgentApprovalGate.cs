using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentApprovalGate
{
    Task EnsureApprovedAsync(AgentPluginConfigurationDictionary configuration, string action, string? pluginName);
}