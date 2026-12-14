using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using OmniAgent.Helpers;
using Volo.Abp;

namespace OmniAgent.Extensions;

public static class ObjectDictionaryExtensions
{
    public static object? SetValue(this IDictionary<string, object?> source, string name, object? value, Type type)
    {
        Check.NotNull(name, nameof(name));

        return source[name] = TypeConversionHelper.ChangeType(value, type);
    }

    public static TValue? SetValue<TValue>(this IDictionary<string, object?> source, string name, TValue? value)
    {
        return (TValue?) SetValue(source, name, value, typeof(TValue));
    }

    [return: NotNullIfNotNull(nameof(defaultValue))]
    public static object? GetValueOrDefault(this IDictionary<string, object?> source, string name, Type? type = null, object? defaultValue = null)
    {
        var value = source.GetOrDefault(name);

        return type == null ? value ?? defaultValue : TypeConversionHelper.ChangeType(value, type) ?? defaultValue;
    }

    [return: NotNullIfNotNull(nameof(defaultValue))]
    public static TProperty? GetValueOrDefaultAs<TProperty>(this IDictionary<string, object?> source, string name, TProperty? defaultValue = default)
    {
        var value = source.GetOrDefault(name);

        return value == null ? defaultValue : TypeConversionHelper.ChangeType<TProperty>(value);
    }

    public static void RemoveNulls(this IDictionary<string, object?> dict)
    {
        foreach (var key in dict.Keys.ToArray())
        {
            switch (dict[key])
            {
                case null:
                    dict.Remove(key);
                    break;
                case IDictionary<string, object?> nestedDict:
                    nestedDict.RemoveNulls();
                    break;
            }
        }
    }
}