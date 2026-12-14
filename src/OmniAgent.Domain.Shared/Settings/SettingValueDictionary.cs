using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Volo.Abp;
using Volo.Abp.Reflection;
using Volo.Abp.Settings;

namespace OmniAgent.Settings;

public class SettingValueDictionary : Dictionary<string, object?>
{
    public object? SetValue(string name, object? value, Type type)
    {
        Check.NotNull(name, nameof(name));

        return this[name] = ChangeType(value, type);
    }

    public TValue? SetValue<TValue>(string name, TValue? value)
    {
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
        if (value == null)
        {
            return defaultValue;
        }

        if (TypeHelper.IsEnumerable(type, out _, false) && value is string stringValue)
        {
            return stringValue;
        }

        if (TypeHelper.IsPrimitiveExtended(type, includeEnums: true))
        {
            var conversionType = type;
            if (TypeHelper.IsNullable(conversionType))
            {
                conversionType = conversionType.GetFirstGenericArgumentIfNullable();
            }

            if (conversionType == typeof(Guid))
            {
                return TypeDescriptor.GetConverter(conversionType).ConvertFromInvariantString(value.ToString()!);
            }

            if (conversionType.IsEnum)
            {
                return TypeDescriptor.GetConverter(conversionType).ConvertFromInvariantString(value.ToString()!);
            }

            return Convert.ChangeType(value, conversionType, CultureInfo.InvariantCulture);
        }

        throw new AbpException("ChangeType does not support non-primitive types. Use non-generic GetProperty method and handle type casting manually.");
    }

    public static TValue? ChangeTypeAs<TValue>(object? value, TValue? defaultValue = default)
    {
        return (TValue?) ChangeType(value, typeof(TValue), defaultValue);
    }

    public void NormalizeValuesType(IEnumerable<SettingDefinition> settingDefinitions)
    {
        foreach (var settingDefinition in settingDefinitions)
        {
            if (ContainsKey(settingDefinition.Name))
            {
                SetValue(settingDefinition.Name, this[settingDefinition.Name], settingDefinition.GetValueType(typeof(string)));
            }
        }
    }
}