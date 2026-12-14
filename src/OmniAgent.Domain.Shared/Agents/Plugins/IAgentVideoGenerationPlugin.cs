using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentVideoGenerationPlugin : IAgentPlugin
{
    Task<string> GenerateVideoAsync(string prompt, int? width = null, int? height = null, string? imageUrl = null, string? audioUrl = null);
}