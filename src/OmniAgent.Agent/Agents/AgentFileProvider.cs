using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using OmniAgent.Files;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

[Dependency(ReplaceServices = true)]
public class AgentFileProvider : IAgentFileProvider, ITransientDependency
{
    private readonly IFileAppService _fileAppService;

    public AgentFileProvider(IFileAppService fileAppService)
    {
        _fileAppService = fileAppService;
    }

    public async Task<byte[]?> GetContentsAsync(string name)
    {
        return await _fileAppService.GetTempContentForClientAsync(name);
    }

    public async Task<string> SaveAsync(byte[] fileData, string fileName)
    {
        return await _fileAppService.SaveTempForClientAsync(
            new FileSaveDto
            {
                Name = fileName,
                Content = fileData
            }
        );
    }
}