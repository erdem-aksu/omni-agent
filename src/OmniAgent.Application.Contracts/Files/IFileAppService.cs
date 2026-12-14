using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Files;

public interface IFileAppService : IApplicationService
{
    Task<byte[]?> GetBlobContentAsync(string name);

    Task<string> SaveBlobAsync(FileSaveDto input);

    Task DeleteBlobAsync(string name);

    Task<byte[]?> GetTempContentForClientAsync(string name);

    Task<string> SaveTempForClientAsync(FileSaveDto input);
}