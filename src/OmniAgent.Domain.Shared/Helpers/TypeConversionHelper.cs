using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Newtonsoft.Json.Linq;
using Volo.Abp.Reflection;

namespace OmniAgent.Helpers;

public static class TypeConversionHelper
{
    [return: NotNullIfNotNull(nameof(value))]
    public static TValue? ChangeType<TValue>(object? value)
    {
        return (TValue?) ChangeType(value, typeof(TValue));
    }

    [return: NotNullIfNotNull(nameof(value))]
    public static TValue? ChangeType<TValue>(object? value, CultureInfo culture)
    {
        return (TValue?) ChangeType(value, typeof(TValue), culture);
    }

    [return: NotNullIfNotNull(nameof(value))]
    public static object? ChangeType(object? value, Type destinationType)
    {
        return ChangeType(value, destinationType, CultureInfo.InvariantCulture);
    }

    [return: NotNullIfNotNull(nameof(value))]
    public static object? ChangeType(object? value, Type destinationType, CultureInfo culture)
    {
        if (value == null || value is string stringValue && string.IsNullOrEmpty(stringValue))
        {
            return TypeHelper.GetDefaultValue(destinationType);
        }

        var sourceType = value.GetType();
        destinationType = TypeHelper.StripNullable(destinationType);

        if (value is JToken jToken)
        {
            try
            {
                return jToken.ToObject(destinationType)!;
            }
            catch
            {
                // ignored
            }
        }

        if (value is JsonElement jsonElement)
        {
            try
            {
                return jsonElement.Deserialize(destinationType)!;
            }
            catch
            {
                // ignored
            }
        }

        var destinationConverter = TypeDescriptor.GetConverter(destinationType);
        if (destinationConverter.CanConvertFrom(value.GetType()))
        {
            return destinationConverter.ConvertFrom(null, culture, value)!;
        }

        var sourceConverter = TypeDescriptor.GetConverter(sourceType);
        if (sourceConverter.CanConvertTo(destinationType))
        {
            return sourceConverter.ConvertTo(null, culture, value, destinationType)!;
        }

        if (destinationType.IsEnum && value is not string)
        {
            return Enum.ToObject(destinationType, value);
        }

        if (!destinationType.IsInstanceOfType(value))
        {
            return Convert.ChangeType(value, destinationType, culture);
        }

        return value;
    }

    public static Expression<Func<TValue, TResult>> FuncToExpression<TValue, TResult>(Func<TValue, TResult> f)
    {
        return x => f(x);
    }

    public static Expression<Action<TValue>> ActionToExpression<TValue>(Action<TValue> f)
    {
        return x => f(x);
    }
}