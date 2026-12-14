using OmniAgent.Permissions;
using Volo.Abp.Settings;

namespace OmniAgent.Settings.Providers;

public class AccountSettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Account", L("SettingGroup:Account"));

        context.Add(
            new SettingDefinition(
                    OmniAgentSettings.Account.IsSelfRegistrationEnabled,
                    false.ToString(),
                    L("Setting:Account.IsSelfRegistrationEnabled"),
                    L("Setting:Account.IsSelfRegistrationEnabledDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Account.EnableLocalLogin,
                    true.ToString(),
                    L("Setting:Account.EnableLocalLogin"),
                    L("Setting:Account.EnableLocalLoginDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group)
        );
    }
}