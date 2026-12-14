using System;
using OmniAgent.Localization;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;
using Volo.Abp.Settings;

namespace OmniAgent.Settings;

public abstract class SettingDefinitionProviderBase : SettingDefinitionProvider
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    protected IStringLocalizerFactory StringLocalizerFactory => LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>();

    protected Type? LocalizationResource { get; set; } = typeof(OmniAgentResource);

    protected LocalizableString L(string name) => new(LocalizationResource, name);

    protected IStringLocalizer Localizer
    {
        get
        {
            field ??= CreateLocalizer();

            return field;
        }
    }

    protected IStringLocalizer CreateLocalizer()
    {
        if (LocalizationResource != null)
        {
            return StringLocalizerFactory.Create(LocalizationResource);
        }

        var localizer = StringLocalizerFactory.CreateDefaultOrNull();
        if (localizer == null)
        {
            throw new AbpException($"Set {nameof(LocalizationResource)} or define the default localization resource type (by configuring the {nameof(AbpLocalizationOptions)}.{nameof(AbpLocalizationOptions.DefaultResourceType)}) to be able to use the {nameof(L)} object!");
        }

        return localizer;
    }
}