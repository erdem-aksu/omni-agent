using FluentValidation;
using OmniAgent.Agents.Plugins;
using OmniAgent.Permissions;
using Volo.Abp.Settings;

namespace OmniAgent.Settings.Providers;

public class ApprovalSettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Approval", L("SettingGroup:Approval"));

        context.Add(
            new SettingDefinition(
                    OmniAgentSettings.Approval.AllowUserChannels,
                    true.ToString(),
                    L("Setting:Approval.AllowUserChannels"),
                    L("Setting:Approval.AllowUserChannelsDescription")
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group)
        );

        foreach (var plugin in LazyServiceProvider.LazyGetRequiredService<AgentPluginManager>().GetAllPluginDefinitions())
        {
            foreach (var field in plugin.ApprovalChannelFields)
            {
                // Keep these invisible to clients: ABP sends the decrypted value of a visible setting to the browser.
                context.Add(
                    new SettingDefinition(
                            OmniAgentSettings.Approval.GetChannelFieldName(plugin.Name, field),
                            displayName: L($"Setting:Approval.{plugin.Name}.{field}"),
                            description: L($"Setting:Approval.{plugin.Name}.{field}Description"),
                            isEncrypted: true
                        ).SetValueType<string>()
                        .SetPermission(OmniAgentPermissions.Settings.Default)
                        .SetUserCondition(OmniAgentSettings.Approval.AllowUserChannels)
                        .SetValidation<string>(r => r.MaximumLength(512), StringLocalizerFactory)
                        .WithProviders(
                            GlobalSettingValueProvider.ProviderName,
                            TenantSettingValueProvider.ProviderName,
                            UserSettingValueProvider.ProviderName
                        )
                        .SetGroup(group)
                );
            }
        }
    }
}