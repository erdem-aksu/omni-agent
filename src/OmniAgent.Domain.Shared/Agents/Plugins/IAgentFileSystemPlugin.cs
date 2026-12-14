using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentFileSystemPlugin : IAgentPlugin
{
    Task<string> ListDirectoryAsync(string path);

    Task<string> ReadTextFileAsync(string path);

    Task<string> WriteTextFileAsync(string path, string content, bool overwrite = true);

    Task<string> CreateDirectoryAsync(string path);

    Task<string> MoveAsync(string sourcePath, string destinationPath);

    Task<string> DeleteAsync(string path);
}
