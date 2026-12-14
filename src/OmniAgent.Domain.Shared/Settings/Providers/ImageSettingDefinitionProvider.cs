using OmniAgent.Permissions;
using FluentValidation;
using Volo.Abp.Settings;

namespace OmniAgent.Settings.Providers;

public class ImageSettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Image", L("SettingGroup:Image"));

        context.Add(
            new SettingDefinition(
                    OmniAgentSettings.File.ImageMaxFileSize,
                    "5",
                    L("Setting:Image.MaxFileSize")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.InclusiveBetween(1, 100))
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.File.ImageMaxWidth,
                    "1920",
                    L("Setting:Image.MaxWidth")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.InclusiveBetween(1, 5000))
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.File.ImageMaxHeight,
                    "1080",
                    L("Setting:Image.MaxHeight")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.InclusiveBetween(1, 5000))
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.File.ImageAllowedExtensions,
                    "jpg;jpeg;png",
                    L("Setting:Image.AllowedExtensions")
                ).SetValueType<string[]>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group)
        );
    }
}