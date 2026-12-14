using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.Localization;

namespace OmniAgent.Localization;

public static class LocalizableStringExtensions
{
    public static LocalizedString Localize(
        this LocalizableString localizableString,
        IStringLocalizerFactory stringLocalizerFactory,
        params object[] arguments)
    {
        var stringLocalizerOrNull = CreateStringLocalizerOrNull(localizableString, stringLocalizerFactory);
        if (stringLocalizerOrNull == null)
        {
            return new LocalizedString(localizableString.Name, localizableString.Name, true);
        }

        var localizedString = stringLocalizerOrNull[localizableString.Name, arguments];
        if (localizedString.ResourceNotFound && localizableString.ResourceName != null)
        {
            var defaultOrNull = stringLocalizerFactory.CreateDefaultOrNull();
            if (defaultOrNull != null)
            {
                localizedString = defaultOrNull[localizableString.Name, arguments];
            }
        }

        return localizedString;
    }

    public static async Task<LocalizedString> LocalizeAsync(
        this LocalizableString localizableString,
        IStringLocalizerFactory stringLocalizerFactory,
        params object[] arguments)
    {
        var localizer = await CreateStringLocalizerOrNullAsync(localizableString, stringLocalizerFactory)
                        ?? throw new AbpException("Set ResourceName or configure the default localization resource type (in the AbpLocalizationOptions)!");

        var localizedString = localizer[localizableString.Name, arguments];
        if (localizedString.ResourceNotFound && localizableString.ResourceName != null)
        {
            var defaultOrNull = stringLocalizerFactory.CreateDefaultOrNull();
            if (defaultOrNull != null)
            {
                localizedString = defaultOrNull[localizableString.Name, arguments];
            }
        }

        return localizedString;
    }

    private static IStringLocalizer? CreateStringLocalizerOrNull(
        LocalizableString localizableString,
        IStringLocalizerFactory stringLocalizerFactory)
    {
        if (localizableString.ResourceType != null)
        {
            return stringLocalizerFactory.Create(localizableString.ResourceType);
        }

        if (localizableString.ResourceName != null)
        {
            var resourceNameOrNull = stringLocalizerFactory.CreateByResourceNameOrNull(localizableString.ResourceName);
            if (resourceNameOrNull != null)
            {
                return resourceNameOrNull;
            }
        }

        return stringLocalizerFactory.CreateDefaultOrNull();
    }

    private static async Task<IStringLocalizer?> CreateStringLocalizerOrNullAsync(
        LocalizableString localizableString,
        IStringLocalizerFactory stringLocalizerFactory)
    {
        if (localizableString.ResourceType != null)
        {
            return stringLocalizerFactory.Create(localizableString.ResourceType);
        }

        if (localizableString.ResourceName != null)
        {
            var localizerOrNullAsync = await stringLocalizerFactory.CreateByResourceNameOrNullAsync(localizableString.ResourceName);
            if (localizerOrNullAsync != null)
            {
                return localizerOrNullAsync;
            }
        }

        return stringLocalizerFactory.CreateDefaultOrNull();
    }
}