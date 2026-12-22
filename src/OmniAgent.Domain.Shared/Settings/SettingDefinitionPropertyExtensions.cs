using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using FluentValidation;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.Settings;

namespace OmniAgent.Settings;

public static class SettingDefinitionPropertyExtensions
{
    public const string GroupPropertyName = "Group";

    public const string ValueTypePropertyName = "ValueType";

    public const string DataTypePropertyName = "DataType";

    public const string ValidationPropertyName = "Validation";

    public const string PermissionPropertyName = "Permission";

    public const string SelectItemsPropertyName = "SelectItems";

    public const string SelectItemsUrlPropertyName = "SelectItemsUrl";

    public const string UserConditionPropertyName = "UserCondition";

    public static SettingDefinition SetGroup(this SettingDefinition setting, SettingGroupDefinition value) =>
        setting.SetProperty(GroupPropertyName, value);

    public static SettingGroupDefinition? GetGroup(this SettingDefinition setting) =>
        setting.GetProperty(GroupPropertyName) as SettingGroupDefinition;

    public static SettingDefinition SetValueType(this SettingDefinition setting, Type value) =>
        setting.SetProperty(ValueTypePropertyName, value);

    public static SettingDefinition SetValueType<TValue>(this SettingDefinition setting) =>
        setting.SetValueType(typeof(TValue));

    [return: NotNullIfNotNull(nameof(defaultValue))]
    public static Type? GetValueType(this SettingDefinition setting, Type? defaultValue = null) =>
        setting.GetProperty(ValueTypePropertyName) as Type ?? defaultValue;

    public static SettingDefinition SetDataType(this SettingDefinition setting, DataType value) =>
        setting.SetProperty(DataTypePropertyName, value);

    public static DataType? GetDataType(this SettingDefinition setting) =>
        setting.GetProperty<DataType>(DataTypePropertyName);

    public static SettingDefinition SetValidation<TValue>(
        this SettingDefinition setting,
        Action<IRuleBuilderInitial<SettingValueDictionary, TValue?>>? validation,
        IStringLocalizerFactory? localizerFactory = null)
    {
        Action<SettingValueDictionaryValidator> action = v =>
        {
            v.RuleFor(f => f.GetValueOrDefault(setting.Name, null, null))
                .Configure(
                    p =>
                    {
                        p.PropertyName = setting.Name;
                        p.SetDisplayName(localizerFactory != null ? setting.DisplayName.Localize(localizerFactory) : setting.Name);
                    }
                )
                .Must(
                    o =>
                    {
                        if (o == null)
                        {
                            return true;
                        }

                        var valueType = setting.GetValueType();

                        if (valueType == null)
                        {
                            return true;
                        }

                        try
                        {
                            SettingValueDictionary.ChangeType(o, valueType);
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

                        var rule = v.RuleFor(f => f.GetValueOrDefaultAs<TValue>(setting.Name, default))
                            .Configure(
                                p =>
                                {
                                    p.PropertyName = setting.Name;
                                    p.SetDisplayName(localizerFactory != null ? setting.DisplayName.Localize(localizerFactory) : setting.Name);
                                }
                            );

                        validation.Invoke(rule);
                    }
                );
        };

        return setting.SetProperty(ValidationPropertyName, action);
    }

    public static Action<SettingValueDictionaryValidator>? GetValidation(this SettingDefinition setting) =>
        setting.GetProperty(ValidationPropertyName) as Action<SettingValueDictionaryValidator>
        ?? setting.SetValidation<object>(null).GetValidation();

    public static SettingDefinition SetPermission(this SettingDefinition setting, string value) =>
        setting.SetProperty(PermissionPropertyName, value);

    public static string? GetPermission(this SettingDefinition setting) =>
        setting.GetProperty<string>(PermissionPropertyName);

    public static SettingDefinition SetUserCondition(this SettingDefinition setting, string value) =>
        setting.SetProperty(UserConditionPropertyName, value);

    public static string? GetUserCondition(this SettingDefinition setting) =>
        setting.GetProperty<string>(UserConditionPropertyName);

    public static SettingDefinition SetSelectItems(this SettingDefinition setting, List<NameValue> value) =>
        setting.SetProperty(SelectItemsPropertyName, value);

    public static List<NameValue>? GetSelectItems(this SettingDefinition setting) =>
        setting.GetProperty(SelectItemsPropertyName) as List<NameValue>;

    public static SettingDefinition SetSelectItemsUrl(this SettingDefinition setting, string value) =>
        setting.SetProperty(SelectItemsUrlPropertyName, value);

    public static string? GetSelectItemsUrl(this SettingDefinition setting) =>
        setting.GetProperty<string>(SelectItemsUrlPropertyName);

    public static bool HasProperty(this SettingDefinition source, string name)
    {
        return source.Properties.ContainsKey(name);
    }

    public static object? GetProperty(this SettingDefinition source, string name, object? defaultValue = null)
    {
        return source.Properties.GetOrDefault(name) ?? defaultValue;
    }

    public static TProperty? GetProperty<TProperty>(this SettingDefinition source, string name, TProperty? defaultValue = default)
    {
        return SettingValueDictionary.ChangeTypeAs(source.GetProperty(name), defaultValue);
    }

    public static TSource SetProperty<TSource>(
        this TSource source,
        string name,
        object value)
        where TSource : SettingDefinition
    {
        source.Properties[name] = value;

        return source;
    }

    public static TSource RemoveProperty<TSource>(this TSource source, string name)
        where TSource : SettingDefinition
    {
        source.Properties.Remove(name);

        return source;
    }
}