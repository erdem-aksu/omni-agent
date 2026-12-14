using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentTextGenerationPlugin : IAgentPlugin
{
    Task<string> GenerateTextAsync(string prompt, int? maxTokens = null, double? temperature = null);
}