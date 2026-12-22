using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Identity;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Settings;
using Volo.Abp.Auditing;
using Volo.Abp.AuditLogging;
using Volo.Abp.BlobStoring.FileSystem;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Emailing;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Identity;
using Volo.Abp.Localization;
using Volo.Abp.MailKit;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.OpenIddict;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.PermissionManagement.OpenIddict;
using Volo.Abp.SettingManagement;
using Volo.Abp.TextTemplating.Razor;
using Volo.Abp.Uow;
using Volo.Abp.VirtualFileSystem;

namespace OmniAgent;

[DependsOn(
    typeof(OmniAgentDomainSharedModule),
    typeof(AbpIdentityDomainModule),
    typeof(AbpAuditLoggingDomainModule),
    typeof(AbpFeatureManagementDomainModule),
    typeof(AbpOpenIddictDomainModule),
    typeof(AbpPermissionManagementDomainOpenIddictModule),
    typeof(AbpPermissionManagementDomainIdentityModule),
    typeof(AbpSettingManagementDomainModule),
    typeof(AbpBlobStoringMinioModule),
    typeof(AbpBlobStoringFileSystemModule),
    typeof(AbpEmailingModule),
    typeof(AbpMailKitModule),
    typeof(AbpDistributedLockingModule),
    typeof(AbpTextTemplatingRazorModule),
    typeof(OmniAgentDomainCommonModule)
)]
public class OmniAgentDomainModule : AbpModule
{
    private const string PlaceholderPrefix = "REPLACE_WITH_";

    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        var placeholderKeys = context.Services.GetConfiguration().AsEnumerable()
            .Where(x => x.Value?.StartsWith(PlaceholderPrefix, StringComparison.Ordinal) == true)
            .Select(x => x.Key)
            .ToList();

        if (placeholderKeys.Count > 0)
        {
            throw new InvalidOperationException(
                $"These settings still contain placeholder values: {string.Join(", ", placeholderKeys)}. Set real values in appsettings.secrets.json (scripts/setup-local.ps1 generates them).");
        }
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpUnitOfWorkDefaultOptions>(
            options => { options.TransactionBehavior = UnitOfWorkTransactionBehavior.Disabled; }
        );

        Configure<AbpVirtualFileSystemOptions>(
            options => { options.FileSets.AddEmbedded<OmniAgentDomainModule>(); }
        );

        Configure<AbpLocalizationOptions>(
            options =>
            {
                options.Languages.Add(new LanguageInfo("en", "en", "English"));
                options.Languages.Add(new LanguageInfo("tr", "tr", "Türkçe"));
            }
        );

        Configure<IdentityOptions>(
            options => { options.User.RequireUniqueEmail = true; }
        );

        Configure<AbpAuditingOptions>(
            options =>
            {
                options.AlwaysLogOnException = false;
                options.IsEnabledForAnonymousUsers = false;
                options.IsEnabledForGetRequests = false;
                options.IgnoredTypes.AddIfNotContains(typeof(SettingValueDictionary));
            }
        );

        Configure<SettingManagementOptions>(
            options => { options.SaveStaticSettingsToDatabase = false; }
        );

        Configure<AbpMultiTenancyOptions>(options => { options.IsEnabled = false; });

        Configure<AbpRazorTemplateCSharpCompilerOptions>(
            options =>
            {
                options.References.Add(MetadataReference.CreateFromFile(typeof(OmniAgentDomainModule).Assembly.Location));
                options.References.Add(MetadataReference.CreateFromFile(typeof(OmniAgentDomainSharedModule).Assembly.Location));
            }
        );

    }
}