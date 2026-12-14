using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Data;

internal static class CollectionMerger
{
    public static void MergeByKey<TSource, TDestination>(
        ICollection<TDestination> existing,
        IEnumerable<TSource>? incoming,
        Func<TSource, object> sourceKey,
        Func<TDestination, object> destinationKey,
        Action<TSource, TDestination> mapExisting,
        Func<TSource, TDestination> createNew)
        where TDestination : class
    {
        if (incoming == null)
        {
            return;
        }

        var existingByKey = new Dictionary<object, TDestination>();
        foreach (var item in existing)
        {
            var key = destinationKey(item);
            if (!existingByKey.ContainsKey(key))
            {
                existingByKey.Add(key, item);
            }
        }

        var matchedKeys = new HashSet<object>();
        foreach (var source in incoming)
        {
            var key = sourceKey(source);
            if (existingByKey.TryGetValue(key, out var match) && matchedKeys.Add(key))
            {
                mapExisting(source, match);
            }
            else
            {
                existing.Add(createNew(source));
            }
        }

        foreach (var item in existing.ToList())
        {
            var key = destinationKey(item);
            if (existingByKey.ContainsKey(key) && !matchedKeys.Contains(key))
            {
                existing.Remove(item);
            }
        }
    }
}