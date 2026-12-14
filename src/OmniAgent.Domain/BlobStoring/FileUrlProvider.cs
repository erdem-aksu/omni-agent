using System;
using System.Diagnostics.CodeAnalysis;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.BlobStoring;

public class FileUrlProvider : IFileUrlProvider, IScopedDependency
{
    protected IBlobContainerConfigurationProvider BlobConfigurationProvider { get; }

    protected IBlobNormalizeNamingService BlobNormalizeNamingService { get; }

    public FileUrlProvider(
        IBlobContainerConfigurationProvider blobConfigurationProvider,
        IBlobNormalizeNamingService blobNormalizeNamingService)
    {
        BlobConfigurationProvider = blobConfigurationProvider;
        BlobNormalizeNamingService = blobNormalizeNamingService;
    }

    [return: NotNullIfNotNull("path")]
    public string? GetFileUrl(string? path, string container = DefaultContainer.Name)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        var configuration = BlobConfigurationProvider.Get(container);
        var minioBucketName = configuration.GetMinioConfiguration().BucketName;
        var containerName = !string.IsNullOrWhiteSpace(minioBucketName) ? minioBucketName : container;

        var publicUrl = configuration.GetPublicUrl()?.EnsureEndsWith('/');

        var blobNormalizeNaming = BlobNormalizeNamingService.NormalizeNaming(configuration, containerName, path);

        return publicUrl + blobNormalizeNaming.ContainerName + "/" + blobNormalizeNaming.BlobName;
    }

    [return: NotNullIfNotNull("url")]
    public string? RemoveFileUrl(string? url, string container = DefaultContainer.Name)
    {
        if (string.IsNullOrEmpty(url))
        {
            return url;
        }

        var configuration = BlobConfigurationProvider.Get(container);
        var minioBucketName = configuration.GetMinioConfiguration().BucketName;
        var containerName = !string.IsNullOrWhiteSpace(minioBucketName) ? minioBucketName : container;

        var publicUrl = configuration.GetPublicUrl()?.EnsureEndsWith('/');

        var normalizedContainerName = BlobNormalizeNamingService.NormalizeContainerName(configuration, containerName);

        return url.Replace(publicUrl + normalizedContainerName + "/", "");
    }

    public string? GetPublicUrl(string container = DefaultContainer.Name)
    {
        var configuration = BlobConfigurationProvider.Get(container);

        return configuration.GetPublicUrl()?.EnsureEndsWith('/');
    }
}