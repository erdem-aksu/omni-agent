using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using StackExchange.Redis;
using Volo.Abp;

namespace OmniAgent.Extensions;

public static class CacheExtensions
{
    private static readonly FieldInfo RedisDatabaseField;
    private static readonly FieldInfo? MemoryCacheField;
    private static readonly FieldInfo? MemoryCacheCoherentStateField;

    static CacheExtensions()
    {
        RedisDatabaseField = Check.NotNull(typeof(RedisCache).GetField("_cache", BindingFlags.NonPublic | BindingFlags.Instance), nameof(RedisDatabaseField));
        MemoryCacheField = typeof(MemoryDistributedCache).GetField("_memCache", BindingFlags.NonPublic | BindingFlags.Instance);
        MemoryCacheCoherentStateField = typeof(MemoryCache).GetField("_coherentState", BindingFlags.NonPublic | BindingFlags.Instance);
    }

    public static void RemoveByPrefix(this IDistributedCache cache, string prefix)
    {
        switch (cache)
        {
            case RedisCache redisCache:
                RemoveByPrefix(redisCache, prefix);
                break;
            case MemoryDistributedCache memoryDistributedCache:
                RemoveByPrefix(memoryDistributedCache, prefix);
                break;
        }
    }

    public static void RemoveByPattern(this IDistributedCache cache, string pattern)
    {
        switch (cache)
        {
            case RedisCache redisCache:
                RemoveByPattern(redisCache, pattern);
                break;
            case MemoryDistributedCache memoryDistributedCache:
                RemoveByPattern(memoryDistributedCache, pattern);
                break;
        }
    }

    public static void RemoveByPrefix(this RedisCache cache, string prefix)
    {
        RemoveByPattern(cache, $"{Regex.Escape(prefix)}*");
    }

    public static void RemoveByPattern(this RedisCache cache, string pattern)
    {
        if (RedisDatabaseField.GetValue(cache) is not IDatabase database)
        {
            return;
        }

        var endpoints = database.Multiplexer.GetEndPoints(true);

        foreach (var endpoint in endpoints)
        {
            var server = database.Multiplexer.GetServer(endpoint);
            var keys = server.Keys(database.Database, pattern: pattern).ToArray();
            database.KeyDelete(keys);
        }
    }

    public static void RemoveByPrefix(this MemoryDistributedCache cache, string prefix)
    {
        RemoveByPattern(cache, $"^{prefix}.*");
    }

    public static void RemoveByPattern(this MemoryDistributedCache cache, string pattern)
    {
        if (MemoryCacheField?.GetValue(cache) is not MemoryCache memoryCache)
        {
            return;
        }

        if (MemoryCacheCoherentStateField?.GetValue(memoryCache) is not { } coherentState)
        {
            return;
        }

        var entriesCollectionProperty = coherentState.GetType().GetProperty("EntriesCollection", BindingFlags.NonPublic | BindingFlags.Instance);

        if (entriesCollectionProperty?.GetValue(memoryCache) is not ICollection<KeyValuePair<object, object>> entries)
        {
            return;
        }

        var regex = new Regex(pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
        var matchesKeys = entries.Where(p => regex.IsMatch(p.Key.ToString() ?? string.Empty)).Select(p => p.Key).ToList();

        foreach (var key in matchesKeys)
        {
            memoryCache.Remove(key);
        }
    }

    public static void RemoveByPrefix(this IMemoryCache cache, string prefix)
    {
        RemoveByPattern(cache, $"^{prefix}.*");
    }

    public static void RemoveByPattern(this IMemoryCache cache, string pattern)
    {
        if (MemoryCacheCoherentStateField?.GetValue(cache) is not { } coherentState)
        {
            return;
        }

        var entriesCollectionProperty = coherentState.GetType().GetProperty("EntriesCollection", BindingFlags.NonPublic | BindingFlags.Instance);

        if (entriesCollectionProperty?.GetValue(cache) is not ICollection<KeyValuePair<object, object>> entries)
        {
            return;
        }

        var regex = new Regex(pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
        var matchesKeys = entries.Where(p => regex.IsMatch(p.Key.ToString() ?? string.Empty)).Select(p => p.Key).ToList();

        foreach (var key in matchesKeys)
        {
            cache.Remove(key);
        }
    }
}