using System.Diagnostics.CodeAnalysis;
using Volo.Abp.BlobStoring;

namespace OmniAgent.BlobStoring;

public interface IFileUrlProvider
{
    [return: NotNullIfNotNull("path")]
    string? GetFileUrl(string? path, string container = DefaultContainer.Name);

    [return: NotNullIfNotNull("url")]
    string? RemoveFileUrl(string? url, string container = DefaultContainer.Name);

    string? GetPublicUrl(string container = DefaultContainer.Name);
}