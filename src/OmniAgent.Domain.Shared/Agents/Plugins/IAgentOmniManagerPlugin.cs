using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentOmniManagerPlugin : IAgentPlugin
{
    Task<string> ListAgentsAsync();

    Task<string> GetAgentStatusAsync(string agentReference);

    Task<string> ListAutomationsAsync(string? agentReference = null);

    Task<string> GetRecentAgentLogsAsync(string agentReference, int take = 10, bool onlyErrors = false);

    Task<string> ListModelProvidersAsync();

    Task<string> ProposeActionAsync(string actionType, string title, string parametersJson);
}