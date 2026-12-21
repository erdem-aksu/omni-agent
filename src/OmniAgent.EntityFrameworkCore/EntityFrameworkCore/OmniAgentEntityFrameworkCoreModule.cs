using System;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.EntityFrameworkCore.Cache;
using OmniAgent.EventLogs;
using OmniAgent.Sharing;
using Volo.Abp.AuditLogging;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace OmniAgent.EntityFrameworkCore;

[DependsOn(
    typeof(OmniAgentDomainModule),
    typeof(AbpIdentityEntityFrameworkCoreModule),
    typeof(AbpOpenIddictEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementEntityFrameworkCoreModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(AbpEntityFrameworkCorePostgreSqlModule),
    typeof(AbpAuditLoggingEntityFrameworkCoreModule),
    typeof(AbpFeatureManagementEntityFrameworkCoreModule)
)]
public class OmniAgentEntityFrameworkCoreModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        // https://www.npgsql.org/efcore/release-notes/6.0.html#opting-out-of-the-new-timestamp-mapping-logic
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

        OmniAgentEfCoreEntityExtensionMappings.Configure();
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddAbpDbContext<OmniAgentDbContext>(
            options =>
            {
                /* Remove "includeAllEntities: true" to create
                 * default repositories only for aggregate roots */
                options.AddDefaultRepositories(includeAllEntities: true);
            }
        );

        Configure<AbpDbContextOptions>(
            options =>
            {
                options.Configure(
                    c =>
                    {
                        c.UseNpgsql(
                            builder => builder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
                        );

                        c.DbContextOptions
                            .AddInterceptors(c.ServiceProvider.GetRequiredService<SecondLevelCacheInterceptor>())
                            .ConfigureWarnings(
                                w =>
                                {
                                    w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning);
                                    w.Ignore(CoreEventId.FirstWithoutOrderByAndFilterWarning);
                                    w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning);
                                }
                            );
                    }
                );
            }
        );

        context.Services.AddEFSecondLevelCache(
            options =>
            {
                options.UseCacheKeyPrefix("EF:");
                options.UseCustomCacheProvider<EFCacheServiceProvider>(CacheExpirationMode.Absolute, TimeSpan.FromMinutes(30));
                options.CacheAllQueriesExceptContainingTypes(
                    CacheExpirationMode.Absolute,
                    TimeSpan.FromMinutes(15),
                    typeof(AuditLog),
                    typeof(AuditLogAction),
                    typeof(AuditLogExcelFile),
                    typeof(IdentitySecurityLog),
                    typeof(EntityChange),
                    typeof(EntityPropertyChange),
                    typeof(EventLog),
                    typeof(ResourceShare),
                    typeof(DataProtectionKey)
                );
                options.ConfigureLogging(true);
                options.SkipCacheInvalidationCommands(
                    q => q switch
                    {
                        _ when q.Contains("EventLogs") => true,
                        _ => false
                    }
                );
                options.SkipCachingCommands(
                    q => q switch
                    {
                        _ when q.Contains("__EFMigrationsHistory") => true,
                        _ => false
                    }
                );
            }
        );

        context.Services.AddSingleton<IDbCommandIgnoreCachingProcessor, CurrentTimeQueryIgnoreCachingProcessor>();
    }
}