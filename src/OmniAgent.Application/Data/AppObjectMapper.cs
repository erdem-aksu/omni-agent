using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Mapperly;

namespace OmniAgent.Data;

public interface IAppObjectMapper
{
    IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source);

    IQueryable ProjectTo(IQueryable source, Type sourceType, Type destinationType);
}

public class AppObjectMapper : IAppObjectMapper, ITransientDependency
{
    private static readonly Lazy<IReadOnlyDictionary<(Type Source, Type Destination), (Type MapperType, MethodInfo ProjectToMethod)>> Mappers = new(BuildMapperRegistry);

    private readonly IServiceProvider _serviceProvider;

    public AppObjectMapper(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source)
    {
        if (!Mappers.Value.TryGetValue((typeof(TSource), typeof(TDestination)), out var entry))
        {
            throw new InvalidOperationException($"No Mapperly projection is registered for {typeof(TSource).Name} -> {typeof(TDestination).Name}.");
        }

        var mapper = _serviceProvider.GetRequiredService(entry.MapperType);
        return (IQueryable<TDestination>)entry.ProjectToMethod.Invoke(mapper, [source])!;
    }

    public IQueryable ProjectTo(IQueryable source, Type sourceType, Type destinationType)
    {
        var method = typeof(AppObjectMapper).GetMethod(
            nameof(ProjectTo),
            BindingFlags.Public | BindingFlags.Instance,
            null,
            [typeof(IQueryable<>).MakeGenericType(sourceType)],
            null)!;
        return (IQueryable)method.MakeGenericMethod(sourceType, destinationType).Invoke(this, [source])!;
    }

    private static IReadOnlyDictionary<(Type Source, Type Destination), (Type MapperType, MethodInfo ProjectToMethod)> BuildMapperRegistry()
    {
        var registry = new Dictionary<(Type, Type), (Type, MethodInfo)>();

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }
            catch
            {
                continue;
            }

            foreach (var type in types)
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition || type.ContainsGenericParameters)
                {
                    continue;
                }

                var pair = GetMapperPair(type);
                if (pair == null)
                {
                    continue;
                }

                var method = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == nameof(ProjectTo) && m.GetParameters().Length == 1 && !m.IsGenericMethod);
                if (method == null)
                {
                    continue;
                }

                registry.TryAdd(pair.Value, (type, method));
            }
        }

        return registry;
    }

    private static (Type Source, Type Destination)? GetMapperPair(Type type)
    {
        for (var baseType = type; baseType != null && baseType != typeof(object); baseType = baseType.BaseType)
        {
            if (baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(MapperBase<,>))
            {
                var arguments = baseType.GetGenericArguments();
                return (arguments[0], arguments[1]);
            }
        }

        return null;
    }
}
