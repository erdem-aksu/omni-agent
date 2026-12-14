using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentFileProvider
{
    Task<byte[]?> GetContentsAsync(string name);

    Task<string> SaveAsync(byte[] fileData, string fileName);
}