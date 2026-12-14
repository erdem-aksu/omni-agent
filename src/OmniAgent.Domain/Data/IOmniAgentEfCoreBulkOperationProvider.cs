using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Data;

public interface IOmniAgentEfCoreBulkOperationProvider
{
    Task BulkInsertAsync<TEntity>(
        IRepository<TEntity> repository,
        IEnumerable<TEntity> entities,
        bool autoSave = false,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity;

    Task BulkUpdateAsync<TEntity>(
        IRepository<TEntity> repository,
        IEnumerable<TEntity> entities,
        bool autoSave = false,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity;

    Task BulkDeleteAsync<TEntity>(
        IRepository<TEntity> repository,
        IEnumerable<TEntity> entities,
        bool autoSave = false,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity;

    Task BulkSaveChangesAsync<TEntity>(IRepository<TEntity> repository, CancellationToken cancellationToken = default)
        where TEntity : class, IEntity;
}