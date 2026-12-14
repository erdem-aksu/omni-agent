using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentAudioGenerationPlugin : IAgentPlugin
{
    Task<string> GenerateAudioAsync(
        string prompt,
        string? lyrics = null,
        bool? makeInstrumental = null);
}