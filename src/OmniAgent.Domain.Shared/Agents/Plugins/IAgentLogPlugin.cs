using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentLogPlugin : IAgentPlugin
{
    Task LogMessageAsync(string message);
}