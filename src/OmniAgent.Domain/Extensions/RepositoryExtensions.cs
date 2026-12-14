using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using OmniAgent.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Extensions;

public static class RepositoryExtensions
{
    public static async Task<TEntity?> FindAsync<TEntity, TKey>(
        this IReadOnlyRepository<TEntity, TKey> repository,
        TKey id,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object?>>? include = null)
        where TEntity : class, IEntity<TKey>
    {
        return await repository.FindAsync(e => Equals(e.Id, id), include);
    }

    public static async Task<TEntity?> FindAsync<TEntity, TKey>(
        this IReadOnlyRepository<TEntity, TKey> repository,
        Expression<Func<TEntity, bool>> predicate,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object?>>? include = null)
        where TEntity : class, IEntity<TKey>
    {
        return await repository.AsyncExecuter.FirstOrDefaultAsync(
            (await repository.GetQueryableAsync())
            .If(include != null, include!)
            .Where(predicate)
        );
    }

    public static async Task<TEntity> GetAsync<TEntity, TKey>(
        this IReadOnlyRepository<TEntity, TKey> repository,
        TKey id,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object?>>? include = null)
        where TEntity : class, IEntity<TKey>
    {
        return await repository.FindAsync(e => Equals(e.Id, id), include) ?? throw new EntityNotFoundException(typeof(TEntity), id);
    }

    public static async Task<TEntity> GetAsync<TEntity, TKey>(
        this IReadOnlyRepository<TEntity, TKey> repository,
        Expression<Func<TEntity, bool>> predicate,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object?>>? include = null)
        where TEntity : class, IEntity<TKey>
    {
        return await repository.FindAsync(predicate, include) ?? throw new EntityNotFoundException(typeof(TEntity));
    }

    public static async Task<List<TEntity>> GetListAsync<TEntity>(
        this IReadOnlyRepository<TEntity> repository,
        Expression<Func<TEntity, bool>>? predicate = null,
        Func<IQueryable<TEntity>, IIncludableQueryable<TEntity, object?>>? include = null)
        where TEntity : class, IEntity
    {
        return await repository.AsyncExecuter.ToListAsync(
            (await repository.GetQueryableAsync())
            .If(include != null, include!)
            .WhereIf(predicate != null, predicate!)
        );
    }
}