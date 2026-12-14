using System;
using System.Threading.Tasks;
using OmniAgent.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.DistributedLocking;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace OmniAgent.EntityFrameworkCore;

public class EntityFrameworkCoreOmniAgentDbSchemaMigrator : PendingEfCoreMigrationsChecker<OmniAgentDbContext>, IDbSchemaMigrator
{
    public const string AdminEmailDefaultValue = "admin@test.com";

    private readonly IConfiguration _configuration;

    public EntityFrameworkCoreOmniAgentDbSchemaMigrator(
        IConfiguration configuration,
        IUnitOfWorkManager unitOfWorkManager,
        IServiceProvider serviceProvider,
        ICurrentTenant currentTenant,
        IDistributedEventBus distributedEventBus,
        IAbpDistributedLock abpDistributedLock,
        ILogger<PendingEfCoreMigrationsChecker<OmniAgentDbContext>> logger)
        : base(
            unitOfWorkManager,
            serviceProvider,
            currentTenant,
            distributedEventBus,
            abpDistributedLock,
            logger
        )
    {
        _configuration = configuration;
    }

    public async Task MigrateAsync()
    {
        var adminPassword = _configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(adminPassword) || adminPassword.StartsWith("REPLACE_WITH_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Seed:AdminPassword is not configured. Set it in appsettings.secrets.json (scripts/setup-local.ps1 generates it).");
        }

        var adminEmail = _configuration["Seed:AdminEmail"];

        await SetDataSeedContext(
                new DataSeedContext()
                    .WithProperty(
                        IdentityDataSeedContributor.AdminEmailPropertyName,
                        string.IsNullOrWhiteSpace(adminEmail) ? AdminEmailDefaultValue : adminEmail)
                    .WithProperty(IdentityDataSeedContributor.AdminPasswordPropertyName, adminPassword)
            )
            .CheckAndApplyDatabaseMigrationsAsync();
    }
}