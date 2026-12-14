using System;
using Volo.Abp.BlobStoring;

namespace OmniAgent.BlobStoring;

public static class BlobProviderConfigurationExtensions
{
    public const string PublicUrl = "PublicUrl";
    public const string ContentTypeProvider = "ContentTypeProvider";
    public const string LifecycleEnabled = "LifecycleEnabled";
    public const string LifecyclePrefix = "LifecyclePrefix";
    public const string LifecycleExpiryDays = "LifecycleExpiryDays";

    public static string? GetPublicUrl(this BlobContainerConfiguration configuration)
    {
        return configuration.GetConfigurationOrDefault<string>(PublicUrl);
    }

    public static void SetPublicUrl(this BlobContainerConfiguration configuration, string? value)
    {
        configuration.SetConfiguration(PublicUrl, value);
    }

    public static Func<string, string?>? GetContentTypeProvider(this BlobContainerConfiguration configuration)
    {
        return configuration.GetConfigurationOrDefault<Func<string, string?>>(ContentTypeProvider);
    }

    public static void SetContentTypeProvider(this BlobContainerConfiguration configuration, Func<string, string?>? value)
    {
        configuration.SetConfiguration(ContentTypeProvider, value);
    }

    public static bool GetLifecycleEnabled(this BlobContainerConfiguration configuration)
    {
        return configuration.GetConfigurationOrDefault<bool>(LifecycleEnabled);
    }

    public static void SetLifecycleEnabled(this BlobContainerConfiguration configuration, bool value)
    {
        configuration.SetConfiguration(LifecycleEnabled, value);
    }

    public static string? GetLifecyclePrefix(this BlobContainerConfiguration configuration)
    {
        return configuration.GetConfigurationOrDefault<string>(LifecyclePrefix);
    }

    public static void SetLifecyclePrefix(this BlobContainerConfiguration configuration, string? value)
    {
        configuration.SetConfiguration(LifecyclePrefix, value);
    }

    public static int GetLifecycleExpiryDays(this BlobContainerConfiguration configuration)
    {
        return configuration.GetConfigurationOrDefault<int>(LifecycleExpiryDays);
    }

    public static void SetLifecycleExpiryDays(this BlobContainerConfiguration configuration, int value)
    {
        configuration.SetConfiguration(LifecycleExpiryDays, value);
    }
}