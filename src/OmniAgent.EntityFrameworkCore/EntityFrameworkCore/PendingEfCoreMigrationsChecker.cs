using System;
using System.Linq;
using System.Threading.Tasks;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace OmniAgent.EntityFrameworkCore;

public abstract class PendingEfCoreMigrationsChecker<TDbContext> : ITransientDependency where TDbContext : DbContext
{
    protected ILogger<PendingEfCoreMigrationsChecker<TDbContext>> Logger { get; set; }
    protected IUnitOfWorkManager UnitOfWorkManager { get; }
    protected IServiceProvider ServiceProvider { get; }
    protected ICurrentTenant CurrentTenant { get; }
    protected IDistributedEventBus DistributedEventBus { get; }
    protected IAbpDistributedLock DistributedLockProvider { get; }

    private DataSeedContext? DataSeedContext { get; set; }

    protected PendingEfCoreMigrationsChecker(
        IUnitOfWorkManager unitOfWorkManager,
        IServiceProvider serviceProvider,
        ICurrentTenant currentTenant,
        IDistributedEventBus distributedEventBus,
        IAbpDistributedLock abpDistributedLock,
        ILogger<PendingEfCoreMigrationsChecker<TDbContext>> logger)
    {
        UnitOfWorkManager = unitOfWorkManager;
        ServiceProvider = serviceProvider;
        CurrentTenant = currentTenant;
        DistributedEventBus = distributedEventBus;
        DistributedLockProvider = abpDistributedLock;
        Logger = logger;
    }

    public PendingEfCoreMigrationsChecker<TDbContext> SetDataSeedContext(DataSeedContext dataSeedContext)
    {
        DataSeedContext = dataSeedContext;

        return this;
    }

    public virtual async Task CheckAndApplyDatabaseMigrationsAsync()
    {
        await TryAsync(LockAndApplyDatabaseMigrationsAsync);
    }

    protected virtual async Task LockAndApplyDatabaseMigrationsAsync()
    {
        await using (var handle = await DistributedLockProvider.TryAcquireAsync("Migration"))
        {
            Logger.LogInformation("Lock is acquired for db migration and seeding...");

            if (handle is null)
            {
                Logger.LogWarning("Handle is null because of the locking");
                return;
            }

            var cacheSettings = ServiceProvider.GetRequiredService<IOptions<EFCoreSecondLevelCacheSettings>>().Value;
            var previousCacheState = cacheSettings.IsCachingInterceptorEnabled;
            cacheSettings.IsCachingInterceptorEnabled = false;
            try
            {
                using (CurrentTenant.Change(null))
                {
                    using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
                    {
                        var dbContext = ServiceProvider.GetRequiredService<TDbContext>();

                        var pendingMigrations = await dbContext.Database.GetPendingMigrationsAsync();

                        if (pendingMigrations.Any())
                        {
                            await dbContext.Database.MigrateAsync();
                        }

                        await uow.CompleteAsync();
                    }

                    DataSeedContext ??= new DataSeedContext();
                    await ServiceProvider.GetRequiredService<IDataSeeder>().SeedAsync(DataSeedContext);
                }
            }
            finally
            {
                cacheSettings.IsCachingInterceptorEnabled = previousCacheState;
            }

            Logger.LogInformation("Lock is released for db migration and seeding...");
        }
    }

    private async Task TryAsync(Func<Task> task, int retryCount = 3)
    {
        try
        {
            await task();
        }
        catch (Exception ex)
        {
            retryCount--;

            if (retryCount <= 0)
            {
                throw;
            }

            Logger.LogWarning("{TypeName} has been thrown. The operation will be tried {RetryCount} times more. Exception:\n{Message}", ex.GetType().Name, retryCount, ex.Message);

            await Task.Delay(RandomHelper.GetRandom(5000, 15000));

            await TryAsync(task, retryCount);
        }
    }
}