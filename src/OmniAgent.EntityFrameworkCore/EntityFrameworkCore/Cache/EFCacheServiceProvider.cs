using System;
using System.Collections.Generic;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OmniAgent.Extensions;
using Volo.Abp;
using Volo.Abp.Caching;
using Volo.Abp.Uow;

namespace OmniAgent.EntityFrameworkCore.Cache;

public class EFCacheServiceProvider : IEFCacheServiceProvider
{
    private readonly EFCoreSecondLevelCacheSettings _cacheSettings;
    private readonly IEFDebugLogger _debugLogger;
    private readonly IDistributedCache _distributedCache;
    private readonly IDistributedCache<EFCachedData> _cache;
    private readonly IDistributedCache<HashSet<string>> _dependenciesCache;
    private readonly IDistributedCacheKeyNormalizer _cacheKeyNormalizer;
    private readonly ILogger<IEFCacheServiceProvider> _logger;

    public EFCacheServiceProvider(
        IOptions<EFCoreSecondLevelCacheSettings> cacheSettings,
        IEFDebugLogger debugLogger,
        IDistributedCache distributedCache,
        IDistributedCache<EFCachedData> cache,
        IDistributedCache<HashSet<string>> dependenciesCache,
        IDistributedCacheKeyNormalizer cacheKeyNormalizer,
        ILogger<IEFCacheServiceProvider> logger)
    {
        Check.NotNull(cacheSettings, nameof(cacheSettings));

        _cacheSettings = cacheSettings.Value;
        _debugLogger = debugLogger;
        _distributedCache = distributedCache;
        _cache = cache;
        _dependenciesCache = dependenciesCache;
        _cacheKeyNormalizer = cacheKeyNormalizer;
        _logger = logger;
    }

    [UnitOfWork]
    public void InsertValue(EFCacheKey cacheKey, EFCachedData? value, EFCachePolicy cachePolicy)
    {
        ArgumentNullException.ThrowIfNull(cacheKey);
        ArgumentNullException.ThrowIfNull(cachePolicy);

        if (value == null)
        {
            value = new EFCachedData { IsNull = true };
        }

        var keyHash = cacheKey.KeyHash;

        foreach (var rootCacheKey in cacheKey.CacheDependencies)
        {
            if (string.IsNullOrWhiteSpace(rootCacheKey))
            {
                continue;
            }

            var items = _dependenciesCache.Get(rootCacheKey) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            items.Add(keyHash);

            _dependenciesCache.Set(
                rootCacheKey,
                items,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = cachePolicy.CacheTimeout
                }
            );
        }

        _cache.Set(
            keyHash,
            value,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = cachePolicy.CacheTimeout
            }
        );
    }

    public void ClearAllCachedEntries()
    {
        _distributedCache.RemoveByPrefix(
            _cacheKeyNormalizer.NormalizeKey(
                new DistributedCacheKeyNormalizeArgs(
                    _cacheSettings.CacheKeyPrefix,
                    CacheNameAttribute.GetCacheName<EFCachedData>(),
                    true
                )
            )
        );

        _distributedCache.RemoveByPrefix(
            _cacheKeyNormalizer.NormalizeKey(
                new DistributedCacheKeyNormalizeArgs(
                    _cacheSettings.CacheKeyPrefix,
                    CacheNameAttribute.GetCacheName<HashSet<string>>(),
                    true
                )
            )
        );
    }

    public EFCachedData? GetValue(EFCacheKey cacheKey, EFCachePolicy cachePolicy)
    {
        Check.NotNull(cacheKey, nameof(cacheKey));

        return _cache.Get(cacheKey.KeyHash);
    }

    public void InvalidateCacheDependencies(EFCacheKey cacheKey)
    {
        Check.NotNull(cacheKey, nameof(cacheKey));

        foreach (var rootCacheKey in cacheKey.CacheDependencies)
        {
            if (string.IsNullOrWhiteSpace(rootCacheKey))
            {
                continue;
            }

            var cachedValue = _cache.Get(cacheKey.KeyHash);
            var dependencyKeys = _dependenciesCache.Get(rootCacheKey);
            if (AreRootCacheKeysExpired(cachedValue, dependencyKeys))
            {
                if (_debugLogger.IsLoggerEnabled)
                {
                    _logger.LogDebug(
                        CacheableEventId.QueryResultInvalidated,
                        "Invalidated all of the cache entries due to early expiration of a root cache key[{RootCacheKey}].",
                        rootCacheKey
                    );
                }

                ClearAllCachedEntries();
                return;
            }

            ClearDependencyValues(dependencyKeys);
            _dependenciesCache.Remove(rootCacheKey);
        }
    }

    private void ClearDependencyValues(HashSet<string>? dependencyKeys)
    {
        if (dependencyKeys.IsNullOrEmpty())
        {
            return;
        }

        _cache.RemoveMany(dependencyKeys!);
    }

    private static bool AreRootCacheKeysExpired(
        EFCachedData? cachedValue,
        HashSet<string>? dependencyKeys)
        => cachedValue != null && dependencyKeys.IsNullOrEmpty();
}