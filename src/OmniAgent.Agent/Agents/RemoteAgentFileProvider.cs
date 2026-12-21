using System.Threading.Tasks;
using OmniAgent.Agents.Plugins;
using OmniAgent.Files;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

[Dependency(ReplaceServices = true)]
public class RemoteAgentFileProvider : IAgentFileProvider, ITransientDependency
{
    private readonly IFileAppService _fileAppService;

    public RemoteAgentFileProvider(IFileAppService fileAppService)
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