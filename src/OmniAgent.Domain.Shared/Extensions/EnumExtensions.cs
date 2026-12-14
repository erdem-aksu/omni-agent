using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using Humanizer;
using Microsoft.Extensions.Localization;

namespace OmniAgent.Extensions;

public static class EnumExtensions
{
    public static string GetStringValue(this Enum enumVal)
    {
        var field = enumVal.GetType().GetField(enumVal.ToString());

        var enumMember = field?.GetCustomAttribute<EnumMemberAttribute>(false);

        return enumMember?.Value ?? field?.Name ?? enumVal.ToString();
    }

    public static string GetDisplayName(this Enum enumVal)
    {
        var field = enumVal.GetType().GetField(enumVal.ToString());

        var display = field?.GetCustomAttribute<DisplayAttribute>(false);
        var displayDescription = display?.GetDescription();
        
        if (!string.IsNullOrEmpty(displayDescription))
        {
            return displayDescription;
        }

        var enumMember = field?.GetCustomAttribute<EnumMemberAttribute>(false);

        if (enumMember?.Value != null)
        {
            return enumMember.Value;
        }

        return field?.Name ?? enumVal.ToString();
    }

    public static string GetLocalizedName(this Enum enumVal, IStringLocalizer localizer)
    {
        var enumType = enumVal.GetType();
        var field = enumVal.GetType().GetField(enumVal.ToString());
        var memberName = field?.Name ?? enumVal.ToString();
        var enumValue = (int) (object) enumVal;

        var localizedMemberName = GetStringOrNull(
            [localizer],
            [
                $"Enum:{enumType.Name}.{enumValue}",
                $"Enum:{enumType.Name}.{memberName}",
                $"{enumType.Name}.{enumValue}",
                $"{enumType.Name}.{memberName}",
                memberName
            ]
        );

        return localizedMemberName
               ?? memberName.Transform(CultureInfo.InvariantCulture, To.TitleCase);
    }

    private static string? GetStringOrNull(IStringLocalizer?[] localizers, IEnumerable<string> keys)
    {
        foreach (var key in keys)
        {
            foreach (var l in localizers)
            {
                if (l == null)
                {
                    continue;
                }

                var localizedString = l[key];
                if (!localizedString.ResourceNotFound)
                {
                    return localizedString.Value;
                }
            }
        }

        return null;
    }
}