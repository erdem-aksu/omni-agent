using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Uow;

namespace OmniAgent.EntityFrameworkCore;

public abstract class OmniAgentEntityFrameworkCoreSharedTestBase : AbpTestBaseWithServiceProvider, IDisposable
{
    private static readonly ConcurrentDictionary<Type, Lazy<SharedApplication>> Applications = new();

    private readonly SharedApplication _application;
    private readonly IServiceScope _scope;

    protected OmniAgentEntityFrameworkCoreSharedTestBase()
    {
        _application = Applications.GetOrAdd(GetType(), _ => new(() => SharedApplication.Create(this))).Value;
        _scope = _application.CreateScope();
        ServiceProvider = _scope.ServiceProvider;
    }

    protected virtual void AfterAddApplication(IServiceCollection services)
    {
    }

    protected Task WithUnitOfWorkAsync(Func<Task> func) => _application.RunAsync(new AbpUnitOfWorkOptions(), func);

    protected Task WithUnitOfWorkAsync(AbpUnitOfWorkOptions options, Func<Task> action) =>
        _application.RunAsync(options, action);

    protected Task<TResult> WithUnitOfWorkAsync<TResult>(Func<Task<TResult>> func) =>
        _application.RunAsync(new AbpUnitOfWorkOptions(), func);

    protected Task<TResult> WithUnitOfWorkAsync<TResult>(AbpUnitOfWorkOptions options, Func<Task<TResult>> func) =>
        _application.RunAsync(options, func);

    public void Dispose()
    {
        _scope.Dispose();
        _application.Reset();
    }

    private sealed class SharedApplication : OmniAgentTestBase<OmniAgentEntityFrameworkCoreTestModule>
    {
        private readonly SqliteConnection _snapshot = new("Data Source=:memory:");
        private readonly SqliteConnection _connection;

        [ThreadStatic]
        private static OmniAgentEntityFrameworkCoreSharedTestBase? _creator;

        public SharedApplication()
        {
            _connection = Application.Modules
                .Select(x => x.Instance)
                .OfType<OmniAgentEntityFrameworkCoreTestModule>()
                .Single()
                .Connection;
            _snapshot.Open();
            _connection.BackupDatabase(_snapshot);
        }

        public static SharedApplication Create(OmniAgentEntityFrameworkCoreSharedTestBase creator)
        {
            _creator = creator;

            try
            {
                return new SharedApplication();
            }
            finally
            {
                _creator = null;
            }
        }

        protected override void AfterAddApplication(IServiceCollection services) =>
            _creator!.AfterAddApplication(services);

        public IServiceScope CreateScope() => ServiceProvider.CreateScope();

        public Task RunAsync(AbpUnitOfWorkOptions options, Func<Task> action) => WithUnitOfWorkAsync(options, action);

        public Task<TResult> RunAsync<TResult>(AbpUnitOfWorkOptions options, Func<Task<TResult>> func) =>
            WithUnitOfWorkAsync(options, func);

        public void Reset()
        {
            _snapshot.BackupDatabase(_connection);
            ServiceProvider.GetService<IEFCacheServiceProvider>()?.ClearAllCachedEntries();
        }
    }
}