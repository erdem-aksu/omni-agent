using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace OmniAgent.Data;

public static class PagedListExtensions
{
    public static Task<PagedListDto<TResult>> ToPagedListAsync<TResult>(
        this IQueryable<TResult> queryable,
        PagedListRequestDto request,
        IAsyncQueryableExecuter asyncExecuter)
    {
        return queryable.ToPagedListAsync<TResult>(request, asyncExecuter, query: null);
    }

    public static Task<PagedListDto<TResult>> ToPagedListAsync<TResult>(
        this IQueryable queryable,
        PagedListRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        IAppObjectMapper objectMapper,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
    {
        return queryable.ToPagedListAsync<TResult>(
            request,
            asyncExecuter,
            q =>
            {
                var projection = (IQueryable<TResult>) objectMapper.ProjectTo(q, q.ElementType, typeof(TResult));

                return resultQuery != null ? resultQuery(projection) : projection;
            }
        );
    }

    public static Task<PagedListDto<TResult>> ToPagedListAsync<TSource, TResult>(
        this IQueryable<TSource> queryable,
        PagedListRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        Expression<Func<TSource, TResult>> selector,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
    {
        return queryable.ToPagedListAsync<TResult>(
            request,
            asyncExecuter,
            q =>
            {
                var query = q.Cast<TSource>().Select(selector);

                return resultQuery != null ? resultQuery(query) : query;
            }
        );
    }

    public static Task<PagedListDto<TResult>> ToPagedListAsync<TQueryable, TResult>(
        this IQueryable<TQueryable> queryable,
        PagedListRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        Func<IQueryable<TQueryable>, IQueryable<TResult>>? query)
    {
        return queryable.ToPagedListAsync<TResult>(
            request,
            asyncExecuter,
            query != null ? q => query(q.Cast<TQueryable>()) : null
        );
    }

    public static async Task<PagedListDto<TResult>> ToPagedListAsync<TResult>(
        this IQueryable queryable,
        PagedListRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        Func<IQueryable, IQueryable<TResult>>? query)
    {
        var take = Math.Clamp(request.PageSize, 1, PagedListRequestDto.MaxPageSize);
        var skip = Math.Max(request.PageIndex * take, 0);

        var idProperty = queryable.ElementType.GetProperty("Id");
        if (string.IsNullOrEmpty(request.OrderBy) && idProperty != null)
        {
            queryable = queryable.OrderBy("Id");
        }

        var resultQueryable = query != null ? query(queryable) : queryable.Cast<TResult>();

        if (!string.IsNullOrEmpty(request.OrderBy))
        {
            var orderClauses = request.OrderBy.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var validOrderClauses = new List<string>();

            foreach (var clause in orderClauses)
            {
                var parts = clause.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                var propertyName = parts.ElementAtOrDefault(0);
                var direction = parts.ElementAtOrDefault(1) == "desc" ? "desc" : "asc";

                if (propertyName != null && resultQueryable.ElementType.GetProperty(propertyName) != null)
                {
                    validOrderClauses.Add($"{propertyName} {direction}");
                }
            }

            if (validOrderClauses.Count > 0)
            {
                if (resultQueryable.ElementType.GetProperty("Id") != null
                    && !validOrderClauses.Any(x => x.StartsWith("Id ", StringComparison.OrdinalIgnoreCase)))
                {
                    validOrderClauses.Add("Id asc");
                }

                resultQueryable = resultQueryable.OrderBy(string.Join(", ", validOrderClauses));
            }
        }

        var count = await asyncExecuter.CountAsync(resultQueryable);

        resultQueryable = resultQueryable.Skip(skip).Take(take).AsQueryable();

        var result = await asyncExecuter.ToListAsync(resultQueryable);

        return new PagedListDto<TResult>(result, count, take, request.PageIndex);
    }

    public static Task<PagedListDto<TResult>> ToPagedListAsync<TResult>(
        this IRepository<TResult> repository,
        PagedListRequestDto request)
        where TResult : class, IEntity
    {
        return repository.ToPagedListAsync<TResult, TResult>(request, query: null);
    }

    public static Task<PagedListDto<TResult>> ToPagedListAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        PagedListRequestDto request,
        IAppObjectMapper objectMapper,
        Func<IQueryable<TEntity>, IQueryable<TEntity>>? query = null,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
        where TEntity : class, IEntity
    {
        return repository.ToPagedListAsync<TEntity, TResult>(
            request,
            q =>
            {
                var projection = objectMapper.ProjectTo<TEntity, TResult>(q.If(query != null, x => query!(x.Cast<TEntity>())));

                return resultQuery != null ? resultQuery(projection) : projection;
            }
        );
    }

    public static Task<PagedListDto<TResult>> ToPagedListAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        PagedListRequestDto request,
        Expression<Func<TEntity, TResult>> selector,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
        where TEntity : class, IEntity
    {
        return repository.ToPagedListAsync<TEntity, TResult>(
            request,
            q =>
            {
                var query = q.Cast<TEntity>().Select(selector);

                return resultQuery != null ? resultQuery(query) : query;
            }
        );
    }

    public static async Task<PagedListDto<TResult>> ToPagedListAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        PagedListRequestDto request,
        Func<IQueryable<TEntity>, IQueryable<TResult>>? query) where TEntity : class, IEntity
    {
        var queryable = await repository.GetQueryableAsync();

        return await queryable.ToPagedListAsync(request, repository.AsyncExecuter, query);
    }
}