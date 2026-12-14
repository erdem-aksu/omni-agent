using System;
using System.Reflection;
using Volo.Abp;

namespace OmniAgent.ElasticSearch;

[AttributeUsage(AttributeTargets.Class)]
public class IndexNameAttribute : Attribute
{
    public string Name { get; }

    public IndexNameAttribute(string name)
    {
        Check.NotNullOrWhiteSpace(name, nameof(name));
        Name = name;
    }

    public static string GetName<T>()
    {
        return GetName(typeof(T));
    }

    public static string GetName(Type type)
    {
        var customAttribute = type.GetCustomAttribute<IndexNameAttribute>();
        return customAttribute?.Name ?? type.Name;
    }
}