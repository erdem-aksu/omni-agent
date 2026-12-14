using System.Linq;
using OmniAgent.Permissions;
using FluentValidation;
using Volo.Abp;
using Volo.Abp.Localization;
using Volo.Abp.Settings;
using Volo.Abp.Threading;
using Volo.Abp.Timing;

namespace OmniAgent.Settings.Providers;

public class LocalizationSettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Localization", L("SettingGroup:Localization"));

        var languageProvider = LazyServiceProvider.LazyGetRequiredService<ILanguageProvider>();
        var timezoneProvider = LazyServiceProvider.LazyGetRequiredService<ITimezoneProvider>();

        var languages = AsyncHelper.RunSync(() => languageProvider.GetLanguagesAsync());
        var timezones = timezoneProvider.GetIanaTimezones();

        context.Add(
            new SettingDefinition(
                    OmniAgentSettings.Localization.DefaultLanguage,
                    "en",
                    L("Setting:Localization.DefaultLanguage"),
                    L("Setting:Localization.DefaultLanguageDescription"),
                    true
                )
                .SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(
                    r => r.Cascade(CascadeMode.Stop)
                        .NotEmpty()
                        .Must(s => languages.Any(l => l.CultureName == s)),
                    StringLocalizerFactory
                )
                .SetGroup(group)
                .SetSelectItems([.. languages.Select(l => new NameValue(l.DisplayName, l.CultureName))])
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName,
                    UserSettingValueProvider.ProviderName
                ),
            new SettingDefinition(
                    OmniAgentSettings.Localization.TimeZone,
                    "Europe/Istanbul",
                    L("Setting:Localization.TimeZone"),
                    L("Setting:Localization.TimeZoneDescription"),
                    true
                )
                .SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(
                    r => r.Cascade(CascadeMode.Stop)
                        .NotEmpty()
                        .Must(s => timezones.Any(n => n.Name == s)),
                    StringLocalizerFactory
                )
                .SetGroup(group)
                .SetSelectItems(timezones)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName,
                    UserSettingValueProvider.ProviderName
                )
        );
    }
}