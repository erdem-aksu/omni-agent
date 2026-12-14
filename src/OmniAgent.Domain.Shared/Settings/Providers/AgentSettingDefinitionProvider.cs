using System;
using FluentValidation;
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
                    OmniAgentSettings.Agent.ContainerImageServerAddress,
                    null,
                    L("Setting:Agent.ContainerImageServerAddress")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(256), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.ContainerImage,
                    "omni-agent",
                    L("Setting:Agent.ContainerImage"),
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
                    OmniAgentSettings.Agent.ContainerImageUsername,
                    null,
                    L("Setting:Agent.ContainerImageUsername"),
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
                    OmniAgentSettings.Agent.ContainerImagePassword,
                    null,
                    L("Setting:Agent.ContainerImagePassword"),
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
                    OmniAgentSettings.Agent.ApiEndpoint,
                    "https://localhost:44313",
                    L("Setting:Agent.ApiEndpoint")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.Must(s => Uri.TryCreate(s, UriKind.Absolute, out _)), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.WebEndpoint,
                    null,
                    L("Setting:Agent.WebEndpoint")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.Must(s => string.IsNullOrEmpty(s) || Uri.TryCreate(s, UriKind.Absolute, out _)), StringLocalizerFactory)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    GlobalSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    OmniAgentSettings.Agent.DockerNetwork,
                    null,
                    L("Setting:Agent.DockerNetwork")
                ).SetValueType<string>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .SetValidation<string>(r => r.MaximumLength(128), StringLocalizerFactory)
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