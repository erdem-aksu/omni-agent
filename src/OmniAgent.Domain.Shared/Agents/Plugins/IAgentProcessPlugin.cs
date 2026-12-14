using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentProcessPlugin : IAgentPlugin
{
    Task<string> RunAsync(string command, string arguments, string? workingDirectory = null);
}
