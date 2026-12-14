using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.EntityFrameworkCore;

public class OmniAgentEfCoreBulkOperationProvider : IOmniAgentEfCoreBulkOperationProvider, ITransientDependency
{
    public async Task BulkInsertAsync<TEntity>(
        IRepository<TEntity> repository,
        IEnumerable<TEntity> entities,
        bool autoSave = false,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity
    {
        await repository.InsertManyAsync(entities, autoSave, cancellationToken);
    }

    public async Task BulkUpdateAsync<TEntity>(
        IRepository<TEntity> repository,
        IEnumerable<TEntity> entities,
        bool autoSave = false,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity
    {
        await repository.UpdateManyAsync(entities, autoSave, cancellationToken);
    }

    public async Task BulkDeleteAsync<TEntity>(
        IRepository<TEntity> repository,
        IEnumerable<TEntity> entities,
        bool autoSave = false,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity
    {
        await repository.DeleteManyAsync(entities, autoSave, cancellationToken);
    }

    public async Task BulkSaveChangesAsync<TEntity>(
        IRepository<TEntity> repository,
        CancellationToken cancellationToken = default) where TEntity : class, IEntity
    {
        var dbContext = await repository.GetDbContextAsync();

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}