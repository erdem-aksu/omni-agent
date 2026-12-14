using OmniAgent.Permissions;
using FluentValidation;
using Volo.Abp.Settings;

namespace OmniAgent.Settings.Providers;

public class EmailSettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Email", L("SettingGroup:Email"));

        context.Add(
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.Host,
                    "127.0.0.1",
                    L("Setting:Email.SmtpHost"),
                    L("Setting:Email.SmtpHostDescription")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.Port,
                    "25",
                    L("Setting:Email.SmtpPort"),
                    L("Setting:Email.SmtpPortDescription")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.InclusiveBetween(1, 65535), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.UserName,
                    displayName: L("Setting:Email.SmtpUserName"),
                    description: L("Setting:Email.SmtpUserNameDescription")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.Password,
                    displayName: L("Setting:Email.SmtpPassword"),
                    description: L("Setting:Email.SmtpPasswordDescription"),
                    isEncrypted: true
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.Domain,
                    displayName: L("Setting:Email.SmtpDomain"),
                    description: L("Setting:Email.SmtpDomainDescription")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.EnableSsl,
                    false.ToString(),
                    L("Setting:Email.SmtpEnableSsl"),
                    L("Setting:Email.SmtpEnableSslDescription")
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.Smtp.UseDefaultCredentials,
                    true.ToString(),
                    L("Setting:Email.SmtpUseDefaultCredentials"),
                    L("Setting:Email.SmtpUseDefaultCredentialsDescription")
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.DefaultFromAddress,
                    "",
                    L("Setting:Email.DefaultFromAddress")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.NotNull().MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Emailing.DefaultFromDisplayName,
                    "",
                    L("Setting:Email.DefaultFromDisplayName")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.NotNull().MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group)
        );
    }
}