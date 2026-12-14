using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Core.Bulk;
using Elastic.Clients.Elasticsearch.IndexManagement;

namespace OmniAgent.ElasticSearch;

public interface IElastichSearchService
{
    ElasticsearchClient Client { get; }

    Task<SearchResponse<TDocument>> SearchAsync<TDocument>(
        Action<SearchRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class;

    Task<GetResponse<TDocument>> GetAsync<TDocument>(
        Id id,
        Action<GetRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class;

    Task<IndexResponse> IndexAsync<TDocument>(
        Id id,
        TDocument document,
        CancellationToken ct = default) where TDocument : class;

    Task<BulkResponse> IndexManyAsync<TDocument>(
        IEnumerable<TDocument> documents,
        CancellationToken ct = default) where TDocument : class;

    BulkAllObservable<TDocument> BulkAll<TDocument>(
        IEnumerable<TDocument> documents,
        Action<BulkAllRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class;

    BulkAllObservable<Id> BulkAllDelete<TDocument>(
        IEnumerable<Id> ids,
        Action<BulkAllRequestDescriptor<Id>>? configure = null,
        Action<BulkRequestDescriptor>? configureRequest = null,
        CancellationToken ct = default) where TDocument : class;

    Task<BulkResponse> BulkDelete<TDocument>(
        IEnumerable<TDocument> documents,
        Action<BulkDeleteOperationDescriptor>? configure = null) where TDocument : class;

    Task<DeleteIndexResponse> DeleteIndexAsync(IndexName index, CancellationToken ct = default);

    Task<DeleteIndexResponse> DeleteIndexAsync<TDocument>(CancellationToken ct = default)
        where TDocument : class;

    Task<DeleteResponse> DeleteAsync<TDocument>(
        Id id,
        Action<DeleteRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class;

    Task<DeleteResponse> DeleteAsync(
        IndexName index,
        Id id,
        Action<DeleteRequestDescriptor>? configure = null,
        CancellationToken ct = default);

    Task<DeleteByQueryResponse> DeleteByQueryAsync<TDocument>(
        Action<DeleteByQueryRequestDescriptor<TDocument>>? configure = null,
        CancellationToken ct = default) where TDocument : class;

    string? GetIndexPrefix();

    string GetIndexName<TDocument>(bool wildcard = false) where TDocument : class;
}