using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Linq.Dynamic.Core;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace OmniAgent.Data;

public static class PagedResultExtensions
{
    public static int DefaultMaxResultCount { get; set; } = 10;

    public static int MaxResultCount { get; set; } = 1000;

    public static int ExportMaxResultCount { get; set; } = 100000;

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TResult>(
        this IQueryable<TResult> queryable,
        GridPagedResultRequestDto request,
        IAsyncQueryableExecuter asyncExecuter)
    {
        return queryable.ToPagedResultAsync<TResult>(request, asyncExecuter, query: null);
    }

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TResult>(
        this IQueryable queryable,
        GridPagedResultRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        IAppObjectMapper objectMapper,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
    {
        return queryable.ToPagedResultAsync<TResult>(
            request,
            asyncExecuter,
            q =>
            {
                var projection = (IQueryable<TResult>)objectMapper.ProjectTo(q, q.ElementType, typeof(TResult));

                return resultQuery != null ? resultQuery(projection) : projection;
            }
        );
    }

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TSource, TResult>(
        this IQueryable<TSource> queryable,
        GridPagedResultRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        Expression<Func<TSource, TResult>> selector,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
    {
        return queryable.ToPagedResultAsync<TResult>(
            request,
            asyncExecuter,
            q =>
            {
                var query = q.Cast<TSource>().Select(selector);

                return resultQuery != null ? resultQuery(query) : query;
            }
        );
    }

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TQueryable, TResult>(
        this IQueryable<TQueryable> queryable,
        GridPagedResultRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        Func<IQueryable<TQueryable>, IQueryable<TResult>>? query)
    {
        return queryable.ToPagedResultAsync<TResult>(
            request,
            asyncExecuter,
            query != null ? q => query(q.Cast<TQueryable>()) : null
        );
    }

    public static async Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TResult>(
        this IQueryable queryable,
        GridPagedResultRequestDto request,
        IAsyncQueryableExecuter asyncExecuter,
        Func<IQueryable, IQueryable<TResult>>? query)
    {
        var take = Math.Clamp(request.Top ?? DefaultMaxResultCount, 1, MaxResultCount);
        var skip = Math.Max(request.Skip ?? 0, 0);

        if (request.Export)
        {
            skip = 0;
            take = ExportMaxResultCount;
        }

        var idProperty = queryable.ElementType.GetProperty("Id");
        if (request.Sorts.IsNullOrEmpty() && idProperty != null)
        {
            queryable = queryable.OrderBy("Id");
        }

        var useSelectedItems = !request.SelectedItems.IsNullOrEmpty() && idProperty != null;

        if (useSelectedItems)
        {
            queryable = queryable.Where("@0.Contains(Id)", request.SelectedItems);
            skip = 0;
            take = Math.Min(request.SelectedItems!.Count, ExportMaxResultCount);
        }

        var resultQueryable = query != null ? query(queryable) : queryable.Cast<TResult>();

        if (!useSelectedItems && request.Filters is { Count: > 0 })
        {
            resultQueryable = ApplyFilterDescriptors(resultQueryable, request.Filters);
        }

        if (!useSelectedItems && request.Sorts is { Count: > 0 })
        {
            resultQueryable = resultQueryable.OrderBy(BuildOrderBy(request.Sorts, typeof(TResult)));
        }

        var count = await asyncExecuter.CountAsync(resultQueryable);

        resultQueryable = resultQueryable.Skip(skip).Take(take).AsQueryable();

        var result = await asyncExecuter.ToListAsync(resultQueryable);

        return new GridPagedResultDto<TResult>
        {
            Data = result,
            Total = count
        };
    }

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TResult>(
        this IRepository<TResult> repository,
        GridPagedResultRequestDto request)
        where TResult : class, IEntity
    {
        return repository.ToPagedResultAsync<TResult, TResult>(request, query: null);
    }

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        GridPagedResultRequestDto request,
        IAppObjectMapper objectMapper,
        Func<IQueryable<TEntity>, IQueryable<TEntity>>? query = null,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
        where TEntity : class, IEntity
    {
        return repository.ToPagedResultAsync<TEntity, TResult>(
            request,
            q =>
            {
                var projection = objectMapper.ProjectTo<TEntity, TResult>(q.If(query != null, x => query!(x.Cast<TEntity>())));

                return resultQuery != null ? resultQuery(projection) : projection;
            }
        );
    }

    public static Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        GridPagedResultRequestDto request,
        Expression<Func<TEntity, TResult>> selector,
        Func<IQueryable<TResult>, IQueryable<TResult>>? resultQuery = null)
        where TEntity : class, IEntity
    {
        return repository.ToPagedResultAsync<TEntity, TResult>(
            request,
            q =>
            {
                var query = q.Select(selector);

                return resultQuery != null ? resultQuery(query) : query;
            }
        );
    }

    public static async Task<GridPagedResultDto<TResult>> ToPagedResultAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        GridPagedResultRequestDto request,
        Func<IQueryable<TEntity>, IQueryable<TResult>>? query) where TEntity : class, IEntity
    {
        var queryable = await repository.GetQueryableAsync();

        return await queryable.ToPagedResultAsync(request, repository.AsyncExecuter, query);
    }

    public static async Task<GridPagedResultDto<TResult>> ToMappedPagedResultAsync<TEntity, TResult>(
        this IRepository<TEntity> repository,
        GridPagedResultRequestDto request,
        Func<TEntity, TResult> mapFunc,
        Func<IQueryable<TEntity>, IQueryable<TEntity>>? query = null)
        where TEntity : class, IEntity
    {
        var take = Math.Clamp(request.Top ?? DefaultMaxResultCount, 1, MaxResultCount);
        var skip = Math.Max(request.Skip ?? 0, 0);

        if (request.Export)
        {
            skip = 0;
            take = ExportMaxResultCount;
        }

        var queryable = await repository.GetQueryableAsync();
        if (query != null)
        {
            queryable = query(queryable);
        }

        var useSelectedItems = !request.SelectedItems.IsNullOrEmpty() && typeof(TEntity).GetProperty("Id") != null;
        if (useSelectedItems)
        {
            queryable = queryable.Where("@0.Contains(Id)", request.SelectedItems);
            skip = 0;
            take = Math.Min(request.SelectedItems!.Count, ExportMaxResultCount);
        }

        if (!useSelectedItems && request.Filters is { Count: > 0 })
        {
            queryable = ApplyFilterDescriptors(queryable, request.Filters);
        }

        if (!useSelectedItems && request.Sorts is { Count: > 0 })
        {
            queryable = queryable.OrderBy(BuildOrderBy(request.Sorts, typeof(TEntity)));
        }
        else if (!useSelectedItems)
        {
            queryable = queryable.OrderBy("Id");
        }

        var count = await repository.AsyncExecuter.CountAsync(queryable);
        var entities = await repository.AsyncExecuter.ToListAsync(queryable.Skip(skip).Take(take));

        return new GridPagedResultDto<TResult>
        {
            Data = entities.Select(mapFunc).ToList(),
            Total = count
        };
    }

    private static IQueryable<TResult> ApplyFilterDescriptors<TResult>(
        IQueryable<TResult> queryable,
        IReadOnlyList<GridPagedResultRequestDto.GridFilterDescriptor> filters)
    {
        var parameter = Expression.Parameter(typeof(TResult), "x");
        Expression? combined = null;

        foreach (var filter in filters)
        {
            var expression = BuildFilterExpression(parameter, filter);
            combined = combined == null ? expression : Expression.AndAlso(combined, expression);
        }

        return combined == null
            ? queryable
            : queryable.Where(Expression.Lambda<Func<TResult, bool>>(combined, parameter));
    }

    private static Expression BuildFilterExpression(
        ParameterExpression parameter,
        GridPagedResultRequestDto.GridFilterDescriptor filter)
    {
        var member = ResolveMember(parameter, filter.Property);
        var underlyingType = Nullable.GetUnderlyingType(member.Type) ?? member.Type;

        return filter.FilterOperator switch
        {
            GridPagedResultRequestDto.GridFilterOperator.IsNull => NullComparison(member, negate: false),
            GridPagedResultRequestDto.GridFilterOperator.IsNotNull => NullComparison(member, negate: true),
            GridPagedResultRequestDto.GridFilterOperator.IsEmpty => underlyingType == typeof(string)
                ? Expression.OrElse(
                    NullComparison(member, negate: false),
                    Expression.Equal(member, Expression.Constant(string.Empty, typeof(string))))
                : NullComparison(member, negate: false),
            GridPagedResultRequestDto.GridFilterOperator.IsNotEmpty => underlyingType == typeof(string)
                ? Expression.AndAlso(
                    NullComparison(member, negate: true),
                    Expression.NotEqual(member, Expression.Constant(string.Empty, typeof(string))))
                : NullComparison(member, negate: true),
            GridPagedResultRequestDto.GridFilterOperator.Contains or
            GridPagedResultRequestDto.GridFilterOperator.DoesNotContain or
            GridPagedResultRequestDto.GridFilterOperator.StartsWith or
            GridPagedResultRequestDto.GridFilterOperator.EndsWith or
            GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase or
            GridPagedResultRequestDto.GridFilterOperator.StartsWithIgnoreCase or
            GridPagedResultRequestDto.GridFilterOperator.EndsWithIgnoreCase => BuildStringFilterExpression(member, filter),
            GridPagedResultRequestDto.GridFilterOperator.In or
            GridPagedResultRequestDto.GridFilterOperator.NotIn => BuildInExpression(member, filter),
            _ => BuildComparisonExpression(member, filter)
        };
    }

    private static Expression BuildComparisonExpression(
        Expression member,
        GridPagedResultRequestDto.GridFilterDescriptor filter)
    {
        var memberType = member.Type;
        var underlyingType = Nullable.GetUnderlyingType(memberType) ?? memberType;

        if (filter.FilterValue == null)
        {
            return filter.FilterOperator switch
            {
                GridPagedResultRequestDto.GridFilterOperator.Equals or GridPagedResultRequestDto.GridFilterOperator.EqualsIgnoreCase => NullComparison(member, negate: false),
                GridPagedResultRequestDto.GridFilterOperator.NotEquals or GridPagedResultRequestDto.GridFilterOperator.NotEqualsIgnoreCase => NullComparison(member, negate: true),
                _ => throw new ArgumentException($"Filter value is required for '{filter.Property}'.")
            };
        }

        if (underlyingType == typeof(string) &&
            filter.FilterOperator is not (GridPagedResultRequestDto.GridFilterOperator.Equals or GridPagedResultRequestDto.GridFilterOperator.NotEquals or GridPagedResultRequestDto.GridFilterOperator.EqualsIgnoreCase or GridPagedResultRequestDto.GridFilterOperator.NotEqualsIgnoreCase))
        {
            throw new ArgumentException($"Operator '{filter.FilterOperator}' is not supported for string property '{filter.Property}'.");
        }

        if (underlyingType == typeof(bool) &&
            filter.FilterOperator is not (GridPagedResultRequestDto.GridFilterOperator.Equals or GridPagedResultRequestDto.GridFilterOperator.NotEquals))
        {
            throw new ArgumentException($"Operator '{filter.FilterOperator}' is not supported for boolean property '{filter.Property}'.");
        }

        if (underlyingType == typeof(string) &&
            filter.FilterOperator is GridPagedResultRequestDto.GridFilterOperator.EqualsIgnoreCase or GridPagedResultRequestDto.GridFilterOperator.NotEqualsIgnoreCase)
        {
            var toLower = Expression.Call(member, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
            var lowerConstant = Expression.Constant(filter.FilterValue.ToLowerInvariant(), typeof(string));

            return filter.FilterOperator == GridPagedResultRequestDto.GridFilterOperator.EqualsIgnoreCase
                ? Expression.Equal(toLower, lowerConstant)
                : Expression.NotEqual(toLower, lowerConstant);
        }

        var constant = Expression.Constant(ConvertFilterValue(filter.FilterValue, memberType, filter.Property), memberType);

        return filter.FilterOperator switch
        {
            GridPagedResultRequestDto.GridFilterOperator.Equals or GridPagedResultRequestDto.GridFilterOperator.EqualsIgnoreCase => Expression.Equal(member, constant),
            GridPagedResultRequestDto.GridFilterOperator.NotEquals or GridPagedResultRequestDto.GridFilterOperator.NotEqualsIgnoreCase => Expression.NotEqual(member, constant),
            GridPagedResultRequestDto.GridFilterOperator.GreaterThan => Expression.GreaterThan(member, constant),
            GridPagedResultRequestDto.GridFilterOperator.GreaterThanOrEquals => Expression.GreaterThanOrEqual(member, constant),
            GridPagedResultRequestDto.GridFilterOperator.LessThan => Expression.LessThan(member, constant),
            GridPagedResultRequestDto.GridFilterOperator.LessThanOrEquals => Expression.LessThanOrEqual(member, constant),
            _ => throw new ArgumentException($"Unsupported filter operator '{filter.FilterOperator}' for '{filter.Property}'.")
        };
    }

    private static Expression BuildStringFilterExpression(
        Expression member,
        GridPagedResultRequestDto.GridFilterDescriptor filter)
    {
        var underlyingType = Nullable.GetUnderlyingType(member.Type) ?? member.Type;

        if (underlyingType != typeof(string))
        {
            throw new ArgumentException($"Operator '{filter.FilterOperator}' is only supported for string properties ('{filter.Property}').");
        }

        if (filter.FilterValue == null)
        {
            throw new ArgumentException($"Filter value is required for '{filter.Property}'.");
        }

        var notNull = NullComparison(member, negate: true);

        var ignoreCase = filter.FilterOperator is
            GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase or
            GridPagedResultRequestDto.GridFilterOperator.StartsWithIgnoreCase or
            GridPagedResultRequestDto.GridFilterOperator.EndsWithIgnoreCase;

        var methodName = filter.FilterOperator switch
        {
            GridPagedResultRequestDto.GridFilterOperator.Contains or
            GridPagedResultRequestDto.GridFilterOperator.DoesNotContain or
            GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase => nameof(string.Contains),
            GridPagedResultRequestDto.GridFilterOperator.StartsWith or
            GridPagedResultRequestDto.GridFilterOperator.StartsWithIgnoreCase => nameof(string.StartsWith),
            _ => nameof(string.EndsWith)
        };

        var effectiveMember = ignoreCase
            ? Expression.Call(member, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!)
            : member;
        var effectiveValue = ignoreCase ? filter.FilterValue.ToLowerInvariant() : filter.FilterValue;

        var method = typeof(string).GetMethod(methodName, [typeof(string)])!;
        var call = Expression.Call(effectiveMember, method, Expression.Constant(effectiveValue, typeof(string)));

        return filter.FilterOperator == GridPagedResultRequestDto.GridFilterOperator.DoesNotContain
            ? Expression.AndAlso(notNull, Expression.Not(call))
            : Expression.AndAlso(notNull, call);
    }

    private static Expression BuildInExpression(
        Expression member,
        GridPagedResultRequestDto.GridFilterDescriptor filter)
    {
        var memberType = member.Type;
        var values = string.IsNullOrWhiteSpace(filter.FilterValue)
            ? []
            : filter.FilterValue.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        var array = Array.CreateInstance(memberType, values.Length);

        for (var i = 0; i < values.Length; i++)
        {
            array.SetValue(ConvertFilterValue(values[i], memberType, filter.Property), i);
        }

        var containsMethod = typeof(Enumerable)
            .GetMethods()
            .First(method => method is { Name: nameof(Enumerable.Contains), IsGenericMethodDefinition: true } && method.GetParameters().Length == 2)
            .MakeGenericMethod(memberType);

        var call = Expression.Call(containsMethod, Expression.Constant(array, array.GetType()), member);

        return filter.FilterOperator == GridPagedResultRequestDto.GridFilterOperator.NotIn
            ? Expression.Not(call)
            : call;
    }

    private static Expression NullComparison(Expression member, bool negate)
    {
        if (member.Type.IsValueType && Nullable.GetUnderlyingType(member.Type) == null)
        {
            return Expression.Constant(negate);
        }

        var nullConstant = Expression.Constant(null, member.Type);

        return negate
            ? Expression.NotEqual(member, nullConstant)
            : Expression.Equal(member, nullConstant);
    }

    private static string BuildOrderBy(
        IReadOnlyList<GridPagedResultRequestDto.GridSortDescriptor> sorts,
        Type targetType)
    {
        var parts = sorts.Select(sort =>
        {
            ValidatePropertyPath(sort.Property, targetType);

            var direction = sort.SortOrder == GridPagedResultRequestDto.GridSortOrder.Descending ? "desc" : "asc";

            return $"{sort.Property} {direction}";
        });

        return string.Join(", ", parts);
    }

    private static Expression ResolveMember(Expression source, string propertyPath)
    {
        if (string.IsNullOrWhiteSpace(propertyPath))
        {
            throw new ArgumentException("Filter property is required.");
        }

        Expression current = source;

        foreach (var segment in propertyPath.Split('.'))
        {
            var property = current.Type.GetProperty(segment, BindingFlags.Public | BindingFlags.Instance)
                ?? throw new ArgumentException($"Unknown property '{propertyPath}' on '{source.Type.Name}'.");

            current = Expression.Property(current, property);
        }

        return current;
    }

    private static void ValidatePropertyPath(string propertyPath, Type targetType)
    {
        if (string.IsNullOrWhiteSpace(propertyPath))
        {
            throw new ArgumentException("Sort property is required.");
        }

        var currentType = targetType;

        foreach (var segment in propertyPath.Split('.'))
        {
            var property = currentType.GetProperty(segment, BindingFlags.Public | BindingFlags.Instance)
                ?? throw new ArgumentException($"Unknown sort property '{propertyPath}' on '{targetType.Name}'.");

            currentType = property.PropertyType;
        }
    }

    private static object ConvertFilterValue(string value, Type memberType, string property)
    {
        var underlyingType = Nullable.GetUnderlyingType(memberType) ?? memberType;

        if (underlyingType == typeof(string))
        {
            return value;
        }

        if (underlyingType == typeof(DateTime))
        {
            if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
            {
                throw new ArgumentException($"Invalid filter value '{value}' for '{property}'.");
            }

            return date.Kind switch
            {
                DateTimeKind.Utc => date,
                DateTimeKind.Local => date.ToUniversalTime(),
                _ => throw new ArgumentException(
                    $"Filter value '{value}' for '{property}' has no UTC offset; send dates in the round-trip UTC format, e.g. '2026-12-18T21:00:00.0000000Z'."
                )
            };
        }

        try
        {
            return ConvertFilterValue(value, underlyingType, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException or InvalidCastException)
        {
            try
            {
                return ConvertFilterValue(value, underlyingType, CultureInfo.CurrentCulture);
            }
            catch (Exception inner) when (inner is FormatException or OverflowException or ArgumentException or InvalidCastException)
            {
                throw new ArgumentException($"Invalid filter value '{value}' for '{property}'.", inner);
            }
        }
    }

    private static object ConvertFilterValue(string value, Type underlyingType, CultureInfo culture)
    {
        if (underlyingType.IsEnum)
        {
            return long.TryParse(value, NumberStyles.Integer, culture, out var number)
                ? Enum.ToObject(underlyingType, number)
                : Enum.Parse(underlyingType, value, ignoreCase: true);
        }

        if (underlyingType == typeof(Guid))
        {
            return Guid.Parse(value);
        }

        if (underlyingType == typeof(DateTimeOffset))
        {
            return DateTimeOffset.Parse(value, culture);
        }

        if (underlyingType == typeof(DateOnly))
        {
            return DateOnly.Parse(value, culture);
        }

        if (underlyingType == typeof(TimeOnly))
        {
            return TimeOnly.Parse(value, culture);
        }

        if (underlyingType == typeof(bool))
        {
            return bool.Parse(value);
        }

        return Convert.ChangeType(value, underlyingType, culture);
    }
}