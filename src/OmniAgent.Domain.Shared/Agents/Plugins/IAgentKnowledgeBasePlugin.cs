using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentKnowledgeBasePlugin : IAgentPlugin
{
    Task<string?> SearchAsync(string query, int limit = 5);
}