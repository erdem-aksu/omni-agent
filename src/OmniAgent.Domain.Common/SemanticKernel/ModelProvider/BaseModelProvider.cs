using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.SemanticKernel.ModelProvider;

public abstract class BaseModelProvider : IModelProvider, ITransientDependency
{
    public IAbpLazyServiceProvider LazyServiceProvider { get; set; } = null!;

    protected IDistributedCache<List<ModelInfo>> Cache => LazyServiceProvider.LazyGetRequiredService<IDistributedCache<List<ModelInfo>>>();

    protected IHttpClientFactory HttpClientFactory => LazyServiceProvider.LazyGetRequiredService<IHttpClientFactory>();

    private static ConcurrentDictionary<string, List<ModelInfo>> StaticModels { get; } = new();

    public abstract string ProviderId { get; }

    public abstract Task<List<ModelInfo>> GetAvailableModelsAsync(
        string? apiKey = null,
        string? endpoint = null,
        CancellationToken cancellationToken = default);

    protected async Task SetCacheAsync(
        List<ModelInfo> models,
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(endpoint))
        {
            return;
        }

        var cacheKey = GetType().Name;

        await Cache.SetAsync(
            cacheKey,
            models,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1)
            },
            token: cancellationToken
        );
    }

    protected async Task<List<ModelInfo>?> GetCacheAsync(
        string? endpoint = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(endpoint))
        {
            return null;
        }

        var cacheKey = GetType().Name;

        return await Cache.GetAsync(
            cacheKey,
            token: cancellationToken
        );
    }

    protected List<ModelInfo> GetStaticModels(Func<List<ModelInfo>> modelFactory)
    {
        return StaticModels.GetOrAdd(GetType().Name, _ => modelFactory());
    }
}