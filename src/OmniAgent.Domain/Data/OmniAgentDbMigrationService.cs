using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;

namespace OmniAgent.Data;

public class OmniAgentDbMigrationService : ITransientDependency
{
    public ILogger<OmniAgentDbMigrationService> Logger { get; set; }

    private readonly IEnumerable<IDbSchemaMigrator> _dbSchemaMigrators;

    private readonly IAbpDistributedLock _distributedLock;

    public OmniAgentDbMigrationService(
        IEnumerable<IDbSchemaMigrator> dbSchemaMigrators,
        IAbpDistributedLock distributedLock)
    {
        _distributedLock = distributedLock;
        _dbSchemaMigrators = dbSchemaMigrators;

        Logger = NullLogger<OmniAgentDbMigrationService>.Instance;
    }

    public async Task MigrateAsync()
    {
        await using var handle = await _distributedLock.TryAcquireAsync("DbMigration", TimeSpan.FromMinutes(5))
                                 ?? throw new AbpException("Timed out waiting for another instance to finish database migrations.");

        Logger.LogInformation("Started database migrations...");

        await MigrateDatabaseSchemaAsync();

        Logger.LogInformation("Successfully completed database migrations.");
    }

    private async Task MigrateDatabaseSchemaAsync()
    {
        foreach (var migrator in _dbSchemaMigrators)
        {
            await migrator.MigrateAsync();
        }
    }
}