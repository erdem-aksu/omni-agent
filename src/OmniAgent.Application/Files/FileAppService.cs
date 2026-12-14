using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.BlobStoring;
using OmniAgent.Permissions;
using Volo.Abp.BlobStoring;
using Volo.Abp.Auditing;

namespace OmniAgent.Files;

[Authorize]
public class FileAppService : OmniAgentAppService, IFileAppService
{
    private IBlobContainer DefaultBlobContainer { get; }
    private IBlobContainer<TempBlobContainer> TempBlobContainer { get; }
    private IFileUrlProvider FileUrlProvider { get; }

    public FileAppService(
        IFileUrlProvider fileUrlProvider,
        IBlobContainer defaultBlobContainer,
        IBlobContainer<TempBlobContainer> tempBlobContainer)
    {
        FileUrlProvider = fileUrlProvider;
        DefaultBlobContainer = defaultBlobContainer;
        TempBlobContainer = tempBlobContainer;
    }

    [Authorize(OmniAgentPermissions.Files.Default)]
    public async Task<byte[]?> GetBlobContentAsync(string name)
    {
        name = FileUrlProvider.RemoveFileUrl(name);

        return await DefaultBlobContainer.GetAllBytesOrNullAsync(name);
    }

    [Authorize(OmniAgentPermissions.Files.Save)]
    public async Task<string> SaveBlobAsync(FileSaveDto input)
    {
        input.Name = FileUrlProvider.RemoveFileUrl(input.Name);

        try
        {
            input.Content = ImageResizer.ResizeToWebp(input.Content, input.ResizeWidth ?? 0, input.ResizeHeight ?? 0);
            input.Name = Path.ChangeExtension(input.Name, ".jpg");
        }
        catch
        {
            // ignored
        }

        await DefaultBlobContainer.SaveAsync(input.Name, input.Content);

        return FileUrlProvider.GetFileUrl(input.Name);
    }

    [Authorize(OmniAgentPermissions.Files.Save)]
    public async Task DeleteBlobAsync(string name)
    {
        name = FileUrlProvider.RemoveFileUrl(name);

        await DefaultBlobContainer.DeleteAsync(name);
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<byte[]?> GetTempContentForClientAsync(string name)
    {
        _ = GetCallerAgentId();

        var containerName = TempBlobContainer.GetBlobContainerName();
        name = FileUrlProvider.RemoveFileUrl(name, containerName);

        return await TempBlobContainer.GetAllBytesOrNullAsync(name);
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<string> SaveTempForClientAsync(FileSaveDto input)
    {
        _ = GetCallerAgentId();

        var containerName = TempBlobContainer.GetBlobContainerName();
        var newFileName = Guid.NewGuid().ToString("N") + Path.GetExtension(input.Name).ToLowerInvariant();
        input.Name = FileUrlProvider.RemoveFileUrl(newFileName, containerName);

        await TempBlobContainer.SaveAsync(input.Name, input.Content);

        return FileUrlProvider.GetFileUrl(input.Name, containerName);
    }
}