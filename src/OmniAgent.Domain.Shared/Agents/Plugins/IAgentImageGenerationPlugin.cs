using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentImageGenerationPlugin : IAgentPlugin
{
    Task<string> GenerateImageAsync(string prompt, int? width = null, int? height = null);
}