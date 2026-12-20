using FluentValidation;
using OmniAgent.Agents;
using OmniAgent.Permissions;
using Volo.Abp.Settings;

namespace OmniAgent.Settings.Providers;

public class AgentSettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Agent", L("SettingGroup:Agent"));

        context.Add(
            new SettingDefinition(
                    OmniAgentSettings.Agent.LatestVersion,
                    "1.0.0",
                    L("Setting:Agent.LatestVersion"),
                    isVisibleToClients: true
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(32), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.AutoUpdateEnabled,
                    "false",
                    L("Setting:Agent.AutoUpdateEnabled"),
                    isVisibleToClients: true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.WorkerPeriod,
                    "600000",
                    L("Setting:Agent.WorkerPeriod")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(60000), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.MonthlyTokenLimit,
                    "0",
                    L("Setting:Agent.MonthlyTokenLimit")
                ).SetValueType<long>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<long>(r => r.GreaterThanOrEqualTo(0), StringLocalizerFactory)
                // The user value is an administrator override. Keep this setting invisible to clients, so users cannot write it.
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName,
                    UserSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.MaxConcurrentAutomations,
                    "5",
                    L("Setting:Agent.MaxConcurrentAutomations")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(1), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.LogRetentionDays,
                    "14",
                    L("Setting:Agent.LogRetentionDays")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(1), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.AuditLogRetentionDays,
                    "365",
                    L("Setting:Agent.AuditLogRetentionDays")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(1), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.Automation.RunRetentionDays,
                    "30",
                    L("Setting:Agent.Automation.RunRetentionDays")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(1), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.Automation.MaxModelRequestsPerStep,
                    AutomationRunLimits.DefaultMaxModelRequestsPerStep.ToString(),
                    L("Setting:Agent.Automation.MaxModelRequestsPerStep")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(
                    r => r.InclusiveBetween(1, AutomationRunLimits.MaxModelRequestsPerStepLimit),
                    StringLocalizerFactory
                )
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.Automation.MaxConsecutiveFailures,
                    "5",
                    L("Setting:Agent.Automation.MaxConsecutiveFailures")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(
                    r => r.InclusiveBetween(0, AutomationRunLimits.MaxConsecutiveFailuresLimit),
                    StringLocalizerFactory
                )
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.Chat.RateLimitRequestsPerMinute,
                    "0",
                    L("Setting:Agent.ChatRateLimitRequestsPerMinute")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(0), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.Chat.RateLimitRequestsPerHour,
                    "0",
                    L("Setting:Agent.ChatRateLimitRequestsPerHour")
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<int>(r => r.GreaterThanOrEqualTo(0), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group)
        );
    }
}