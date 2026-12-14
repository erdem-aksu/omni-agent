using System.Threading.Tasks;
using EFCoreSecondLevelCacheInterceptor;
using OmniAgent.Cache;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus;

namespace OmniAgent.EntityFrameworkCore.Cache;

public class EFCacheClearEventHandler : ILocalEventHandler<EFCacheClearEventData>, ITransientDependency
{
    private IEFCacheServiceProvider Cache { get; }

    public EFCacheClearEventHandler(IEFCacheServiceProvider cache)
    {
        Cache = cache;
    }

    public Task HandleEventAsync(EFCacheClearEventData eventData)
    {
        Cache.ClearAllCachedEntries();

        return Task.CompletedTask;
    }
}