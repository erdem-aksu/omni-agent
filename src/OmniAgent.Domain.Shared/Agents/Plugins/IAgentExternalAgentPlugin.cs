using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentExternalAgentPlugin : IAgentPlugin
{
    Task<string> RunAsync(string prompt, string? additionalArguments = null, string? workingDirectory = null);
}
