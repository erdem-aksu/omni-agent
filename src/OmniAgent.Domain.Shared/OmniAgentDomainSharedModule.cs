using System;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Json;
using OmniAgent.Localization;
using Volo.Abp.AuditLogging;
using Volo.Abp.FeatureManagement;
using Volo.Abp.FluentValidation;
using Volo.Abp.Identity;
using Volo.Abp.Json.SystemTextJson;
using Volo.Abp.Json.SystemTextJson.JsonConverters;
using Volo.Abp.Localization;
using Volo.Abp.Localization.ExceptionHandling;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Validation.Localization;
using Volo.Abp.VirtualFileSystem;

namespace OmniAgent;

[DependsOn(
    typeof(AbpAuditLoggingDomainSharedModule),
    typeof(AbpFeatureManagementDomainSharedModule),
    typeof(AbpIdentityDomainSharedModule),
    typeof(AbpOpenIddictDomainSharedModule),
    typeof(AbpPermissionManagementDomainSharedModule),
    typeof(AbpSettingManagementDomainSharedModule),
    typeof(AbpFluentValidationModule),
    typeof(AbpJsonSystemTextJsonModule)
)]
public class OmniAgentDomainSharedModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        OmniAgentGlobalFeatureConfigurator.Configure();
        OmniAgentModuleExtensionConfigurator.Configure();

        AutoAddAgentPluginDefinitionProviders(context.Services);
        AutoAddAgentModelProviderDefinitionProviders(context.Services);
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpVirtualFileSystemOptions>(options => { options.FileSets.AddEmbedded<OmniAgentDomainSharedModule>(); });

        Configure<AbpClockOptions>(
            options => { options.Kind = DateTimeKind.Utc; }
        );

        Configure<AbpLocalizationOptions>(
            options =>
            {
                options.Resources
                    .Add<OmniAgentResource>("en")
                    .AddBaseTypes(typeof(AbpValidationResource))
                    .AddBaseResources("AbpExceptionHandling")
                    .AddVirtualJson("/Localization/OmniAgent");

                options.DefaultResourceType = typeof(OmniAgentResource);
            }
        );

        Configure<AbpExceptionLocalizationOptions>(
            options =>
            {
                options.MapCodeNamespace("OmniAgent", typeof(OmniAgentResource));
                options.MapCodeNamespace("Volo.Account", typeof(OmniAgentResource));
            }
        );

        Configure<AbpSettingOptions>(
            options =>
            {
                options.DefinitionProviders.RemoveAll(
                    t => new[]
                    {
                        "Volo.Abp.Emailing.EmailSettingProvider",
                        "Volo.Abp.Account.Settings.AccountSettingDefinitionProvider",
                        "Volo.Abp.Localization.LocalizationSettingProvider",
                        "Volo.Abp.Timing.TimingSettingProvider",
                        "Volo.Abp.Identity.AbpIdentitySettingDefinitionProvider"
                    }.Contains(t.FullName)
                );
            }
        );

        Configure<AbpSystemTextJsonSerializerOptions>(
            options =>
            {
                options.JsonSerializerOptions.Converters.ReplaceOne(c => c is ObjectToInferredTypesConverter, new ExtendedObjectToInferredTypesConverter());
                options.JsonSerializerOptions.Converters.Add(new DBNullJsonConverter());
            }
        );
    }

    private static void AutoAddAgentPluginDefinitionProviders(IServiceCollection services)
    {
        var definitionProviders = new List<Type>();

        services.OnRegistered(
            context =>
            {
                if (typeof(IAgentPluginDefinitionProvider).IsAssignableFrom(context.ImplementationType))
                {
                    definitionProviders.Add(context.ImplementationType);
                }
            }
        );

        services.Configure<AgentPluginOptions>(options => { options.DefinitionProviders.AddIfNotContains(definitionProviders); });
    }

    private static void AutoAddAgentModelProviderDefinitionProviders(IServiceCollection services)
    {
        var definitionProviders = new List<Type>();

        services.OnRegistered(
            context =>
            {
                if (typeof(IAgentModelProviderDefinitionProvider).IsAssignableFrom(context.ImplementationType))
                {
                    definitionProviders.Add(context.ImplementationType);
                }
            }
        );

        services.Configure<AgentModelProviderOptions>(options => { options.DefinitionProviders.AddIfNotContains(definitionProviders); });
    }
}