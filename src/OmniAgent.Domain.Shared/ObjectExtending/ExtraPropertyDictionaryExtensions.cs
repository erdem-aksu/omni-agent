using System;
using System.Collections.Generic;
using FluentValidation;
using Microsoft.Extensions.Localization;
using OmniAgent.Extensions;
using OmniAgent.Helpers;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.ObjectExtending;

namespace OmniAgent.ObjectExtending;

public static class ExtraPropertyDictionaryExtensions
{
    public const string ValidationPropertyName = "PropertyValidation";

    public static bool HasProperty(this ExtraPropertyDictionary source, string name)
    {
        return source.ContainsKey(name);
    }

    public static object? GetProperty(this ExtraPropertyDictionary source, string name, Type? type = null, object? defaultValue = null)
    {
        var value = source.GetOrDefault(name);

        return type == null ? value ?? defaultValue : TypeConversionHelper.ChangeType(value, type) ?? defaultValue;
    }

    public static TProperty? GetPropertyAs<TProperty>(this ExtraPropertyDictionary source, string name, TProperty? defaultValue = default)
    {
        var value = source.GetOrDefault(name);

        return value == null ? defaultValue : TypeConversionHelper.ChangeType<TProperty>(value);
    }

    public static object? SetProperty(this ExtraPropertyDictionary source, string name, object? value, Type type)
    {
        Check.NotNull(name, nameof(name));

        return source[name] = TypeConversionHelper.ChangeType(value, type);
    }

    public static TProperty? SetProperty<TProperty>(this ExtraPropertyDictionary source, string name, TProperty value)
    {
        return (TProperty?) SetProperty(source, name, value, typeof(TProperty));
    }

    public static ExtraPropertyDictionary AddProperty(this ExtraPropertyDictionary source, string name, object? value, Type type)
    {
        Check.NotNull(name, nameof(name));

        source[name] = TypeConversionHelper.ChangeType(value, type);

        return source;
    }

    public static ExtraPropertyDictionary AddProperty<TProperty>(this ExtraPropertyDictionary source, string name, TProperty value)
    {
        return AddProperty(source, name, value, typeof(TProperty));
    }

    public static ExtraPropertyDictionary RemoveProperty(this ExtraPropertyDictionary source, string name)
    {
        source.Remove(name);

        return source;
    }

    public static ExtraPropertyDictionary NormalizePropertyTypes<T>(this ExtraPropertyDictionary source)
    {
        return NormalizePropertyTypes(source, typeof(T));
    }

    public static ExtraPropertyDictionary NormalizePropertyTypes(this ExtraPropertyDictionary source, Type objType)
    {
        Check.NotNull(source, nameof(source));

        var extraProperties = new ExtraPropertyDictionary();

        foreach (var property in source)
        {
            var propertyDefinition = ObjectExtensionManager.Instance.GetPropertyOrNull(objType, property.Key);

            extraProperties[property.Key] = propertyDefinition != null
                ? TypeConversionHelper.ChangeType(property.Value, propertyDefinition.Type)
                : property.Value;
        }

        return extraProperties;
    }

    public static ExtraPropertyDictionary NormalizeAndGetExtraProperties(this IHasExtraProperties obj)
    {
        Check.NotNull(obj, nameof(obj));

        var extraProperties = new ExtraPropertyDictionary();

        var sourceType = obj.GetType();

        foreach (var property in obj.ExtraProperties)
        {
            var propertyDefinition = ObjectExtensionManager.Instance.GetPropertyOrNull(sourceType, property.Key);

            extraProperties[property.Key] = propertyDefinition != null
                ? TypeConversionHelper.ChangeType(property.Value, propertyDefinition.Type)
                : property.Value;
        }

        return extraProperties;
    }

    public static ObjectExtensionPropertyInfo SetValidation<TValue>(
        this ObjectExtensionPropertyInfo propertyInfo,
        Action<IRuleBuilderInitial<ExtraPropertyDictionary, TValue?>, IStringLocalizerFactory>? validation)
    {
        Action<ExtraPropertyDictionaryValidator, IStringLocalizerFactory> action = (v, l) =>
        {
            v.RuleFor(f => f.GetValueOrDefaultAs<TValue>(propertyInfo.Name, default))
                .Configure(
                    p =>
                    {
                        p.PropertyName = propertyInfo.Name;
                        p.SetDisplayName(propertyInfo.DisplayName?.Localize(l) ?? propertyInfo.Name);
                    }
                )
                .Must(
                    o =>
                    {
                        if (o == null)
                        {
                            return true;
                        }

                        try
                        {
                            TypeConversionHelper.ChangeType(o, propertyInfo.Type);
                        }
                        catch
                        {
                            return false;
                        }

                        return true;
                    }
                )
                .DependentRules(
                    () =>
                    {
                        if (validation == null)
                        {
                            return;
                        }

                        var rule = v.RuleFor(f => f.GetValueOrDefaultAs<TValue>(propertyInfo.Name, default))
                            .Configure(
                                p =>
                                {
                                    p.PropertyName = propertyInfo.Name;
                                    p.SetDisplayName(propertyInfo.DisplayName?.Localize(l) ?? propertyInfo.Name);
                                }
                            );

                        validation.Invoke(rule, l);
                    }
                );
        };

        propertyInfo.Configuration[ValidationPropertyName] = action;

        return propertyInfo;
    }

    public static Action<ExtraPropertyDictionaryValidator, IStringLocalizerFactory>? GetValidation(this ObjectExtensionPropertyInfo propertyInfo)
    {
        return propertyInfo.Configuration.GetValueOrDefault(ValidationPropertyName) as Action<ExtraPropertyDictionaryValidator, IStringLocalizerFactory>
               ?? propertyInfo.SetValidation<object>(null).Configuration.GetValueOrDefault(ValidationPropertyName) as Action<ExtraPropertyDictionaryValidator, IStringLocalizerFactory>;
    }
}