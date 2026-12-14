using System.Collections.Generic;
using System.Threading.Tasks;
using OmniAgent.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus;

namespace OmniAgent.Blazor.Services;

public class CurrentApplicationConfigurationCacheResetEventHandler :
    ILocalEventHandler<CurrentApplicationConfigurationCacheResetEventData>,
    ITransientDependency
{
    private IDistributedCache Cache { get; }

    private IDistributedCacheKeyNormalizer CacheKeyNormalizer { get; }

    private IHttpContextAccessor HttpContextAccessor { get; }

    private const string ConfigurationCacheKeyPrefix = "ApplicationConfiguration_";

    public CurrentApplicationConfigurationCacheResetEventHandler(
        IDistributedCache cache,
        IDistributedCacheKeyNormalizer cacheKeyNormalizer,
        IHttpContextAccessor httpContextAccessor)
    {
        Cache = cache;
        CacheKeyNormalizer = cacheKeyNormalizer;
        HttpContextAccessor = httpContextAccessor;
    }

    public Task HandleEventAsync(CurrentApplicationConfigurationCacheResetEventData eventData)
    {
        var cacheKey = CacheKeyNormalizer.NormalizeKey(
            new DistributedCacheKeyNormalizeArgs(
                ConfigurationCacheKeyPrefix,
                CacheNameAttribute.GetCacheName(typeof(ApplicationConfigurationDto)),
                true
            )
        );

        Cache.RemoveByPrefix(cacheKey);

        HttpContextAccessor.HttpContext?.Items.RemoveAll(p => p.Key?.ToString()?.StartsWith(ConfigurationCacheKeyPrefix) == true);

        return Task.CompletedTask;
    }
}