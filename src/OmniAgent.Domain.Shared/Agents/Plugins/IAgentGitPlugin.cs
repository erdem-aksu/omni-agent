using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentGitPlugin : IAgentPlugin
{
    Task<string> GetStatusAsync(string repositoryPath);

    Task<string> GetDiffAsync(string repositoryPath);

    Task<string> GetLogAsync(string repositoryPath, int maxCount = 20);
}
