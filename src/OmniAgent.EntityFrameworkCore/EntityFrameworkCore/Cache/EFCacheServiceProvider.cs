using System;
using System.Collections.Generic;
using System.Linq;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OmniAgent.Extensions;
using Volo.Abp;
using Volo.Abp.Caching;
using Volo.Abp.Uow;

namespace OmniAgent.EntityFrameworkCore.Cache;

/// <summary>
/// Every table has a version that changes whenever the table is written. A cached result is stored under the versions
/// of its tables, so a write makes the old results unreachable without any shared list that concurrent readers could overwrite.
/// </summary>
public class EFCacheServiceProvider : IEFCacheServiceProvider
{
    private static readonly TimeSpan VersionLifetime = TimeSpan.FromHours(2);
    private static readonly TimeSpan SnapshotLifetime = TimeSpan.FromMinutes(1);

    private static readonly MemoryCache Snapshots = new(new MemoryCacheOptions());

    private readonly EFCoreSecondLevelCacheSettings _cacheSettings;
    private readonly IDistributedCache _distributedCache;
    private readonly IDistributedCache<EFCachedData> _cache;
    private readonly IDistributedCache<string> _versionCache;
    private readonly IDistributedCacheKeyNormalizer _cacheKeyNormalizer;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public EFCacheServiceProvider(
        IOptions<EFCoreSecondLevelCacheSettings> cacheSettings,
        IDistributedCache distributedCache,
        IDistributedCache<EFCachedData> cache,
        IDistributedCache<string> versionCache,
        IDistributedCacheKeyNormalizer cacheKeyNormalizer,
        IUnitOfWorkManager unitOfWorkManager)
    {
        Check.NotNull(cacheSettings, nameof(cacheSettings));

        _cacheSettings = cacheSettings.Value;
        _distributedCache = distributedCache;
        _cache = cache;
        _versionCache = versionCache;
        _cacheKeyNormalizer = cacheKeyNormalizer;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public void InsertValue(EFCacheKey cacheKey, EFCachedData? value, EFCachePolicy cachePolicy)
    {
        ArgumentNullException.ThrowIfNull(cacheKey);
        ArgumentNullException.ThrowIfNull(cachePolicy);

        if (TakeSnapshot(cacheKey.KeyHash) is not { } versions)
        {
            return;
        }

        _cache.Set(
            GetKey(cacheKey, versions),
            value ?? new EFCachedData { IsNull = true },
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = cachePolicy.CacheTimeout
            }
        );
    }

    public void ClearAllCachedEntries() =>
        _distributedCache.RemoveByPrefix(
            _cacheKeyNormalizer.NormalizeKey(
                new DistributedCacheKeyNormalizeArgs(
                    _cacheSettings.CacheKeyPrefix,
                    CacheNameAttribute.GetCacheName<EFCachedData>(),
                    true
                )
            )
        );

    public EFCachedData? GetValue(EFCacheKey cacheKey, EFCachePolicy cachePolicy)
    {
        Check.NotNull(cacheKey, nameof(cacheKey));

        var versions = ReadVersions(cacheKey);
        var cached = _cache.Get(GetKey(cacheKey, versions));

        if (cached == null)
        {
            SaveSnapshot(cacheKey.KeyHash, versions);
        }

        return cached;
    }

    public void InvalidateCacheDependencies(EFCacheKey cacheKey)
    {
        Check.NotNull(cacheKey, nameof(cacheKey));

        var tables = GetTables(cacheKey);

        ChangeVersions(tables);

        if (_unitOfWorkManager.Current is { } unitOfWork)
        {
            unitOfWork.Disposed += (_, _) => ChangeVersions(tables);
        }
    }

    private static string GetKey(EFCacheKey cacheKey, string versions) => $"{cacheKey.KeyHash}:{versions}";

    private static void SaveSnapshot(string keyHash, string versions)
    {
        lock (Snapshots)
        {
            var snapshot = Snapshots.TryGetValue(keyHash, out string? existing) && existing != versions ? null : versions;

            Snapshots.Set(keyHash, snapshot, SnapshotLifetime);
        }
    }

    private static string? TakeSnapshot(string keyHash)
    {
        lock (Snapshots)
        {
            Snapshots.TryGetValue(keyHash, out string? versions);
            Snapshots.Remove(keyHash);

            return versions;
        }
    }

    private static List<string> GetTables(EFCacheKey cacheKey) =>
        cacheKey.CacheDependencies
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Order(StringComparer.Ordinal)
            .ToList();

    private string ReadVersions(EFCacheKey cacheKey)
    {
        var tables = GetTables(cacheKey);

        return tables.Count == 0
            ? string.Empty
            : string.Join('-', _versionCache.GetMany(tables).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Value ?? "0"));
    }

    private void ChangeVersions(IEnumerable<string> tables)
    {
        var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = VersionLifetime };

        foreach (var table in tables)
        {
            _versionCache.Set(table, Guid.NewGuid().ToString("N"), options);
        }
    }
}