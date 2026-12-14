using System;
using System.Collections.Concurrent;
using System.Reflection;
using Volo.Abp.BlobStoring;

namespace OmniAgent.BlobStoring;

public static class BlobContainerExtensions
{
    private static readonly ConcurrentDictionary<Type, FieldInfo> InnerBlobContainerPropertyCache = new();
    private static readonly PropertyInfo BlobProviderProperty = typeof(BlobContainer).GetProperty("Provider", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo BlobConfigurationProperty = typeof(BlobContainer).GetProperty("Configuration", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo BlobContainerNameProperty = typeof(BlobContainer).GetProperty("ContainerName", BindingFlags.Instance | BindingFlags.NonPublic)!;

    public static IBlobProvider GetBlobProvider(this IBlobContainer blobContainer)
    {
        return (IBlobProvider) BlobProviderProperty.GetValue(GetBlobContainer(blobContainer))!;
    }

    public static BlobContainerConfiguration GetBlobConfiguration(this IBlobContainer blobContainer)
    {
        return (BlobContainerConfiguration) BlobConfigurationProperty.GetValue(GetBlobContainer(blobContainer))!;
    }

    public static string GetBlobContainerName(this IBlobContainer blobContainer)
    {
        return (string) BlobContainerNameProperty.GetValue(GetBlobContainer(blobContainer))!;
    }

    private static IBlobContainer GetBlobContainer(this IBlobContainer blobContainer)
    {
        var blobContainerType = blobContainer.GetType();

        if (!blobContainerType.IsGenericType)
        {
            return blobContainer;
        }

        var innerBlobContainerProperty = InnerBlobContainerPropertyCache.GetOrAdd(
            blobContainerType,
            _ => blobContainerType.GetField("Container", BindingFlags.Instance | BindingFlags.NonPublic)!
        );

        return (IBlobContainer) innerBlobContainerProperty.GetValue(blobContainer)!;
    }
}