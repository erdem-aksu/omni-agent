using System;
using System.Linq;
using System.Reflection;
using OmniAgent.Localization;

namespace OmniAgent.Data;

public static class EntityFrameworkCachedQueryExtensions
{
    private static readonly Type? EntityQueryProviderType
        = Type.GetType("Microsoft.EntityFrameworkCore.Query.Internal.EntityQueryProvider, Microsoft.EntityFrameworkCore");

    private static readonly Type? EFCachedQueryExtensionsType
        = Type.GetType("EFCoreSecondLevelCacheInterceptor.EFCachedQueryExtensions, EFCoreSecondLevelCacheInterceptor");

    private static readonly MethodInfo? CacheableMethod1
        = EFCachedQueryExtensionsType?
            .GetMethod(
                nameof(Cacheable),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0)), typeof(int), typeof(TimeSpan)]
            );

    private static readonly MethodInfo? CacheableMethod2
        = EFCachedQueryExtensionsType?
            .GetMethod(
                nameof(Cacheable),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0)), typeof(int), typeof(TimeSpan), typeof(string[]), typeof(string)]
            );

    private static readonly MethodInfo? CacheableMethod3
        = EFCachedQueryExtensionsType?
            .GetMethod(
                nameof(Cacheable),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0)), typeof(int), typeof(TimeSpan), typeof(string[])]
            );

    private static readonly MethodInfo? CacheableMethod4
        = EFCachedQueryExtensionsType?
            .GetMethod(
                nameof(Cacheable),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0)), typeof(int), typeof(TimeSpan), typeof(string)]
            );

    private static readonly MethodInfo? CacheableMethod5
        = EFCachedQueryExtensionsType?
            .GetMethod(
                nameof(Cacheable),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0))]
            );

    private static readonly MethodInfo? NotCacheableMethod
        = EFCachedQueryExtensionsType?
            .GetMethod(
                nameof(NotCacheable),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0))]
            );

    public static IQueryable<TType> Cacheable<TType>(
        this IQueryable<TType> query,
        CacheExpirationMode expirationMode,
        TimeSpan timeout)
    {
        var method = CacheableMethod1?.MakeGenericMethod(typeof(TType));

        if (method == null || !query.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            return query;
        }

        return (IQueryable<TType>) method.Invoke(null, [query, (int) expirationMode, timeout])!;
    }

    public static IQueryable<TType> Cacheable<TType>(
        this IQueryable<TType> query,
        CacheExpirationMode expirationMode,
        TimeSpan timeout,
        string[] cacheDependencies,
        string saltKey)
    {
        var method = CacheableMethod2?.MakeGenericMethod(typeof(TType));

        if (method == null || !query.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            return query;
        }

        return (IQueryable<TType>) method.Invoke(null, [query, (int) expirationMode, timeout, cacheDependencies, saltKey])!;
    }

    public static IQueryable<TType> Cacheable<TType>(
        this IQueryable<TType> query,
        CacheExpirationMode expirationMode,
        TimeSpan timeout,
        string[] cacheDependencies)
    {
        var method = CacheableMethod3?.MakeGenericMethod(typeof(TType));

        if (method == null || !query.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            return query;
        }

        return (IQueryable<TType>) method.Invoke(null, [query, (int) expirationMode, timeout, cacheDependencies])!;
    }

    public static IQueryable<TType> Cacheable<TType>(
        this IQueryable<TType> query,
        CacheExpirationMode expirationMode,
        TimeSpan timeout,
        string saltKey)
    {
        var method = CacheableMethod4?.MakeGenericMethod(typeof(TType));

        if (method == null || !query.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            return query;
        }

        return (IQueryable<TType>) method.Invoke(null, [query, (int) expirationMode, timeout, saltKey])!;
    }

    public static IQueryable<TType> Cacheable<TType>(this IQueryable<TType> query)
    {
        var method = CacheableMethod5?.MakeGenericMethod(typeof(TType));

        if (method == null || !query.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            return query;
        }

        return (IQueryable<TType>) method.Invoke(null, [query])!;
    }

    public static IQueryable<TType> NotCacheable<TType>(this IQueryable<TType> query)
    {
        var method = NotCacheableMethod?.MakeGenericMethod(typeof(TType));

        if (method == null || !query.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            return query;
        }

        return (IQueryable<TType>) method.Invoke(null, [query])!;
    }
}

[DisableLocalization]
public enum CacheExpirationMode
{
    Absolute,

    Sliding
}