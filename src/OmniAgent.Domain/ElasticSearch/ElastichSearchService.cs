using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Bulk;
using Elastic.Clients.Elasticsearch.IndexManagement;
using Elastic.Transport;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.ElasticSearch;

public class ElastichSearchService : IElastichSearchService, IScopedDependency
{
    private ElasticSearchOptions Options { get; }

    public ElasticsearchClient Client { get; }

    public ElastichSearchService(IOptions<ElasticSearchOptions> options)
    {
        Options = options.Value;

        var connectionSettings = Options.Nodes.IsNullOrEmpty()
            ? new ElasticsearchClientSettings(Options.Node)
            : new ElasticsearchClientSettings(new StaticNodePool(Options.Nodes!));

        connectionSettings.RequestTimeout(TimeSpan.FromMinutes(2));

#if DEBUG
        connectionSettings.DisableDirectStreaming();
#endif

        Client = new ElasticsearchClient(connectionSettings);
    }

    public Task<SearchResponse<TDocument>> SearchAsync<TDocument>(
        Action<SearchRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.SearchAsync<TDocument>(
            d =>
            {
                d.Indices(GetIndexName<TDocument>())
                    .Timeout("2s");

                configure?.Invoke(d);
            },
            ct
        );
    }

    public Task<GetResponse<TDocument>> GetAsync<TDocument>(
        Id id,
        Action<GetRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class
    {
        configure ??= _ => { };

        return Client.GetAsync(GetIndexName<TDocument>(), id, configure, ct);
    }

    public Task<IndexResponse> IndexAsync<TDocument>(
        Id id,
        TDocument document,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.IndexAsync(document, d => d.Id(id).Index(GetIndexName<TDocument>()), ct);
    }

    public Task<BulkResponse> IndexManyAsync<TDocument>(
        IEnumerable<TDocument> documents,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.IndexManyAsync(documents, GetIndexName<TDocument>(), ct);
    }

    public BulkAllObservable<TDocument> BulkAll<TDocument>(
        IEnumerable<TDocument> documents,
        Action<BulkAllRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.BulkAll(
            documents,
            d =>
            {
                d.Index(GetIndexName<TDocument>())
                    .BackOffTime("30s")
                    .BackOffRetries(2)
                    .RefreshOnCompleted()
                    .Size(1000);

                configure?.Invoke(d);
            },
            ct
        );
    }

    public BulkAllObservable<Id> BulkAllDelete<TDocument>(
        IEnumerable<Id> ids,
        Action<BulkAllRequestDescriptor<Id>>? configure = null,
        Action<BulkRequestDescriptor>? configureRequest = null,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.BulkAll(
            ids,
            d =>
            {
                d.Index(GetIndexName<TDocument>())
                    .BackOffTime("30s")
                    .BackOffRetries(2)
                    .RefreshOnCompleted()
                    .Size(1000)
                    .BufferToBulk((bd, list) =>
                        {
                            bd.DeleteMany(GetIndexName<TDocument>(), list);

                            configureRequest?.Invoke(bd);
                        }
                    );

                configure?.Invoke(d);
            },
            ct
        );
    }

    public Task<BulkResponse> BulkDelete<TDocument>(
        IEnumerable<TDocument> documents,
        Action<BulkDeleteOperationDescriptor>? configure = null) where TDocument : class
    {
        return Client.BulkAsync(
            b => b.Delete(
                documents,
                d =>
                {
                    d.Index(GetIndexName<TDocument>());

                    configure?.Invoke(d);
                }
            )
        );
    }

    public Task<DeleteIndexResponse> DeleteIndexAsync(IndexName index, CancellationToken ct = default)
    {
        return Client.Indices.DeleteAsync(index, ct);
    }

    public Task<DeleteIndexResponse> DeleteIndexAsync<TDocument>(CancellationToken ct = default) where TDocument : class
    {
        return Client.Indices.DeleteAsync(GetIndexName<TDocument>(), ct);
    }

    public Task<DeleteResponse> DeleteAsync<TDocument>(
        Id id,
        Action<DeleteRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.DeleteAsync<TDocument>(
            id,
            d =>
            {
                d.Index(GetIndexName<TDocument>());

                configure?.Invoke(d);
            },
            ct
        );
    }

    public Task<DeleteResponse> DeleteAsync(
        IndexName index,
        Id id,
        Action<DeleteRequestDescriptor>? configure = null,
        CancellationToken ct = default)
    {
        configure ??= _ => { };

        return Client.DeleteAsync(GetIndexPrefix() + index, id, configure, ct);
    }

    public Task<DeleteByQueryResponse> DeleteByQueryAsync<TDocument>(
        Action<DeleteByQueryRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class
    {
        return Client.DeleteByQueryAsync<TDocument>(
            d =>
            {
                d.Indices(GetIndexName<TDocument>());

                configure?.Invoke(d);
            },
            ct
        );
    }

    public string? GetIndexPrefix()
    {
        return Options.IndexPrefix?.EnsureEndsWith('-');
    }

    public string GetIndexName<TDocument>(bool wildcard = false) where TDocument : class
    {
        var indexName = GetIndexPrefix() + IndexNameAttribute.GetName<TDocument>();

        return wildcard ? indexName + "*" : indexName;
    }
}