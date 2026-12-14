using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Helpers;
using Volo.Abp;
using Volo.Abp.Reflection;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginConfigurationDictionary : Dictionary<string, object?>
{
    public object? SetValue(string name, object? value, Type type)
    {
        Check.NotNull(name, nameof(name));

        return this[name] = ChangeType(value, type);
    }

    public TValue? SetValue<TValue>(string name, TValue? value)
    {
        if (value == null)
        {
            Remove(name);
            return default;
        }

        return (TValue?) SetValue(name, value, typeof(TValue));
    }

    public object GetValue(string name, Type? type = null)
    {
        return GetValueOrDefault(name, type)
               ?? throw new AbpException($"Could not find a value with the given name: {name}");
    }

    public TValue GetValue<TValue>(string name)
    {
        return GetValueOrDefaultAs<TValue>(name)
               ?? throw new AbpException($"Could not find a value with the given name: {name}");
    }

    public object? GetValueOrDefault(string name, Type? type = null, object? defaultValue = null)
    {
        var value = this.GetOrDefault(name);

        return type == null ? value ?? defaultValue : ChangeType(value, type, defaultValue);
    }

    public TValue? GetValueOrDefaultAs<TValue>(string name, TValue? defaultValue = default)
    {
        var value = GetValueOrDefault(name);

        return ChangeTypeAs(value, defaultValue);
    }

    public static object? ChangeType(object? value, Type type, object? defaultValue = null)
    {
        if (TypeHelper.IsEnumerable(type, out _, false) && value is string stringValue)
        {
            value = stringValue.Split(";", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }

        return value == null ? defaultValue : TypeConversionHelper.ChangeType(value, type);
    }

    public static TValue? ChangeTypeAs<TValue>(object? value, TValue? defaultValue = default)
    {
        return value == null ? defaultValue : TypeConversionHelper.ChangeType<TValue>(value);
    }

    public AgentPluginConfigurationDictionary NormalizeValuesType(IEnumerable<AgentPluginFieldDefinition> fieldDefinitions)
    {
        foreach (var fieldDefinition in fieldDefinitions)
        {
            if (ContainsKey(fieldDefinition.Name))
            {
                SetValue(fieldDefinition.Name, this[fieldDefinition.Name], fieldDefinition.ValueType);
            }
        }

        return this;
    }

    public AgentPluginConfigurationDictionary CleanEncrypted(IEnumerable<AgentPluginFieldDefinition> fieldDefinitions)
    {
        foreach (var fieldDefinition in fieldDefinitions)
        {
            if (ContainsKey(fieldDefinition.Name) && fieldDefinition.IsEncrypted)
            {
                Remove(fieldDefinition.Name);
            }
        }

        return this;
    }

    public AgentPluginConfigurationDictionary SetDefaultValues(IEnumerable<AgentPluginFieldDefinition> fieldDefinitions)
    {
        foreach (var fieldDefinition in fieldDefinitions)
        {
            if (!ContainsKey(fieldDefinition.Name) && fieldDefinition.DefaultValue != null)
            {
                SetValue(fieldDefinition.Name, fieldDefinition.DefaultValue, fieldDefinition.ValueType);
            }
        }

        return this;
    }
}