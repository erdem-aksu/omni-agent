using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Query;
using Volo.Abp;

namespace OmniAgent.Data;

public static class EntityFrameworkQueryableExtensions
{
    private static readonly Type? EntityQueryProviderType
        = Type.GetType("Microsoft.EntityFrameworkCore.Query.Internal.EntityQueryProvider, Microsoft.EntityFrameworkCore");

    private static readonly Type? EntityFrameworkQueryableExtensionsType
        = Type.GetType("Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions, Microsoft.EntityFrameworkCore");

    private static readonly MethodInfo? ExecuteAsyncMethod = EntityQueryProviderType?.GetMethod("ExecuteAsync");

    #region Include

    private static readonly MethodInfo? IncludeMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetTypeInfo()
            .GetDeclaredMethods(nameof(Include))
            .Single(
                mi =>
                    mi.GetGenericArguments().Length == 2
                    && mi.GetParameters()
                        .Any(
                            pi => pi.Name == "navigationPropertyPath" && pi.ParameterType != typeof(string)
                        )
            );

    public static IIncludableQueryable<TEntity, TProperty> Include<TEntity, TProperty>(
        this IQueryable<TEntity> source,
        Expression<Func<TEntity, TProperty>> navigationPropertyPath)
        where TEntity : class
    {
        Check.NotNull(navigationPropertyPath, nameof(navigationPropertyPath));

        return source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && IncludeMethodInfo != null
            ? new IncludableQueryable<TEntity, TProperty>((IQueryable<TEntity>) IncludeMethodInfo.MakeGenericMethod(typeof(TEntity), typeof(TProperty)).Invoke(null, [source, navigationPropertyPath])!)
            : new IncludableQueryable<TEntity, TProperty>(source);
    }

    private static readonly MethodInfo? ThenIncludeAfterEnumerableMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetTypeInfo()
            .GetDeclaredMethods(nameof(ThenInclude))
            .Where(mi => mi.GetGenericArguments().Length == 3)
            .Single(
                mi =>
                {
                    var typeInfo = mi.GetParameters()[0].ParameterType.GenericTypeArguments[1];
                    return typeInfo.IsGenericType
                           && typeInfo.GetGenericTypeDefinition() == typeof(IEnumerable<>);
                }
            );

    private static readonly MethodInfo? ThenIncludeAfterReferenceMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetTypeInfo()
            .GetDeclaredMethods(nameof(ThenInclude))
            .Single(
                mi => mi.GetGenericArguments().Length == 3
                      && mi.GetParameters()[0].ParameterType.GenericTypeArguments[1].IsGenericParameter
            );

    public static IIncludableQueryable<TEntity, TProperty> ThenInclude<TEntity, TPreviousProperty, TProperty>(
        this IIncludableQueryable<TEntity, IEnumerable<TPreviousProperty>> source,
        Expression<Func<TPreviousProperty, TProperty>> navigationPropertyPath)
        where TEntity : class
        => source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && ThenIncludeAfterEnumerableMethodInfo != null
            ? new IncludableQueryable<TEntity, TProperty>(
                (IQueryable<TEntity>) ThenIncludeAfterEnumerableMethodInfo.MakeGenericMethod(
                        typeof(TEntity),
                        typeof(TPreviousProperty),
                        typeof(TProperty)
                    )
                    .Invoke(null, [source, navigationPropertyPath])!
            )
            : new IncludableQueryable<TEntity, TProperty>(source);

    public static IIncludableQueryable<TEntity, TProperty> ThenInclude<TEntity, TPreviousProperty, TProperty>(
        this IIncludableQueryable<TEntity, TPreviousProperty> source,
        Expression<Func<TPreviousProperty, TProperty>> navigationPropertyPath)
        where TEntity : class
        => source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && ThenIncludeAfterReferenceMethodInfo != null
            ? new IncludableQueryable<TEntity, TProperty>(
                (IQueryable<TEntity>) ThenIncludeAfterReferenceMethodInfo.MakeGenericMethod(
                        typeof(TEntity),
                        typeof(TPreviousProperty),
                        typeof(TProperty)
                    )
                    .Invoke(null, [source, navigationPropertyPath])!
            )
            : new IncludableQueryable<TEntity, TProperty>(source);

    private static readonly MethodInfo? StringIncludeMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetTypeInfo()
            .GetDeclaredMethods(nameof(Include))
            .Single(
                mi => mi.GetParameters()
                    .Any(
                        pi => pi.Name == "navigationPropertyPath" && pi.ParameterType == typeof(string)
                    )
            );

    public static IQueryable<TEntity> Include<TEntity>(
        this IQueryable<TEntity> source,
        [NotParameterized] string navigationPropertyPath)
        where TEntity : class
    {
        Check.NotNullOrEmpty(navigationPropertyPath, nameof(navigationPropertyPath));

        return source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && StringIncludeMethodInfo != null
            ? (IQueryable<TEntity>) StringIncludeMethodInfo.MakeGenericMethod(typeof(TEntity)).Invoke(null, [source, navigationPropertyPath])!
            : source;
    }

    private sealed class IncludableQueryable<TEntity, TProperty> : IIncludableQueryable<TEntity, TProperty>, IAsyncEnumerable<TEntity>
    {
        private readonly IQueryable<TEntity> _queryable;

        public IncludableQueryable(IQueryable<TEntity> queryable)
        {
            _queryable = queryable;
        }

        public Expression Expression
            => _queryable.Expression;

        public Type ElementType
            => _queryable.ElementType;

        public IQueryProvider Provider
            => _queryable.Provider;

        public IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => ((IAsyncEnumerable<TEntity>) _queryable).GetAsyncEnumerator(cancellationToken);

        public IEnumerator<TEntity> GetEnumerator()
            => _queryable.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    #endregion

    #region Tagging

    private static readonly MethodInfo? TagWithMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetMethod(
                nameof(TagWith),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0)), typeof(string)]
            )!;

    private static readonly MethodInfo? TagWithCallSiteMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetMethod(
                nameof(TagWithCallSite),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0)), typeof(string), typeof(int)]
            )!;

    public static IQueryable<T> TagWith<T>(
        this IQueryable<T> source,
        [NotParameterized] string tag)
    {
        Check.NotNullOrEmpty(tag, nameof(tag));

        return source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && TagWithMethodInfo != null
            ? (IQueryable<T>) TagWithMethodInfo.MakeGenericMethod(typeof(T)).Invoke(null, [source, tag])!
            : source;
    }

    public static IQueryable<T> TagWithCallSite<T>(
        this IQueryable<T> source,
        [NotParameterized] [CallerFilePath] string? filePath = null,
        [NotParameterized] [CallerLineNumber] int lineNumber = 0)
    {
        if (TagWithCallSiteMethodInfo is not null && source.Provider.GetType().IsAssignableTo(EntityQueryProviderType))
        {
            var result = TagWithCallSiteMethodInfo.MakeGenericMethod(typeof(T)).Invoke(null, [source, filePath, lineNumber]) as IQueryable<T>;
            return result ?? source;
        }

        return source;
    }

    #endregion

    #region Tracking

    private static readonly MethodInfo? AsTrackingMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetMethod(
                nameof(AsTracking),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0))]
            )!;

    private static readonly MethodInfo? AsNoTrackingMethodInfo
        = EntityFrameworkQueryableExtensionsType?
            .GetMethod(
                nameof(AsNoTracking),
                [typeof(IQueryable<>).MakeGenericType(Type.MakeGenericMethodParameter(0))]
            )!;

    public static IQueryable<T> AsTracking<T>(
        this IQueryable<T> source) =>
        source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && AsTrackingMethodInfo != null
            ? (IQueryable<T>) AsTrackingMethodInfo.MakeGenericMethod(typeof(T)).Invoke(null, [source])!
            : source;

    public static IQueryable<T> AsNoTracking<T>(
        this IQueryable<T> source)
        => source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && AsNoTrackingMethodInfo != null
            ? (IQueryable<T>) AsNoTrackingMethodInfo.MakeGenericMethod(typeof(T)).Invoke(null, [source])!
            : source;

    #endregion

    #region ExecuteDelete

    private static readonly MethodInfo? ExecuteDeleteMethodInfo
        = EntityFrameworkQueryableExtensionsType?.GetTypeInfo().GetDeclaredMethod(nameof(ExecuteDelete))!;

    private static readonly MethodInfo? ExecuteDeleteAsyncMethodInfo
        = EntityFrameworkQueryableExtensionsType?.GetTypeInfo().GetDeclaredMethod(nameof(ExecuteDeleteAsync))!;

    public static int ExecuteDelete<TSource>(this IQueryable<TSource> source)
        => source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && ExecuteDeleteMethodInfo != null
            ? (int) ExecuteDeleteMethodInfo.MakeGenericMethod(typeof(TSource)).Invoke(null, [source])!
            : throw new InvalidOperationException("The provider for the source 'IQueryable' doesn't implement 'IAsyncQueryProvider'.");

    public static Task<int> ExecuteDeleteAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default)
        => source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && ExecuteDeleteAsyncMethodInfo != null
            ? (Task<int>) ExecuteDeleteAsyncMethodInfo.MakeGenericMethod(typeof(TSource)).Invoke(null, [source, cancellationToken])!
            : throw new InvalidOperationException("The provider for the source 'IQueryable' doesn't implement 'IAsyncQueryProvider'.");

    #endregion

    #region ExecuteUpdate

    private static readonly MethodInfo? ExecuteUpdateMethodInfo
        = EntityFrameworkQueryableExtensionsType?.GetMethods(BindingFlags.Static | BindingFlags.NonPublic).SingleOrDefault(m => m.Name == "ExecuteUpdate" && m.GetParameters()[1].ParameterType == typeof(IReadOnlyList<ITuple>));

    public static int ExecuteUpdate<TSource>(
        this IQueryable<TSource> source,
        Action<UpdateSettersBuilder<TSource>> setPropertyCalls)
    {
        var builder = new UpdateSettersBuilder<TSource>();
        setPropertyCalls(builder);
        var setters = builder.BuildSettersExpression();
        return source.Provider.GetType().IsAssignableTo(EntityQueryProviderType) && ExecuteUpdateMethodInfo != null
            ? source.Provider.Execute<int>(Expression.Call(ExecuteUpdateMethodInfo.MakeGenericMethod(typeof(TSource)), source.Expression, setters))
            : throw new InvalidOperationException("The provider for the source 'IQueryable' doesn't implement 'IAsyncQueryProvider'.");
    }

    public static Task<int> ExecuteUpdateAsync<TSource>(
        this IQueryable<TSource> source,
        Action<UpdateSettersBuilder<TSource>> setPropertyCalls,
        CancellationToken cancellationToken = default)
    {
        var builder = new UpdateSettersBuilder<TSource>();
        setPropertyCalls(builder);
        var setters = builder.BuildSettersExpression();
        if (source.Provider.GetType().IsAssignableTo(EntityQueryProviderType)
            && ExecuteUpdateMethodInfo != null
            && ExecuteAsyncMethod != null)
        {
            var methodCallExpression = Expression.Call(ExecuteUpdateMethodInfo.MakeGenericMethod(typeof(TSource)), source.Expression, setters);
            return (Task<int>) ExecuteAsyncMethod.MakeGenericMethod(typeof(Task<int>)).Invoke(source.Provider, [methodCallExpression, cancellationToken])!;
        }

        throw new InvalidOperationException("The provider for the source 'IQueryable' doesn't implement 'IAsyncQueryProvider'.");
    }

    public class UpdateSettersBuilder
    {
        private readonly List<NewExpression> _setters = [];
        private static readonly ConstructorInfo _setterTupleConstructor = typeof(Tuple<Delegate, object>).GetConstructor([typeof(Delegate), typeof(object)])!;

        public virtual NewArrayExpression BuildSettersExpression()
        {
            return Expression.NewArrayInit(typeof(ITuple), _setters);
        }

        public virtual UpdateSettersBuilder SetProperty(
            LambdaExpression propertyExpression,
            LambdaExpression valueExpression)
        {
            var newExpression = Expression.New(_setterTupleConstructor, propertyExpression, valueExpression);
            _setters.Add(newExpression);
            return this;
        }

        public virtual UpdateSettersBuilder SetProperty(
            LambdaExpression propertyExpression,
            Expression valueExpression)
        {
            if (valueExpression.Type.IsValueType)
            {
                valueExpression = Expression.Convert(valueExpression, typeof(object));
            }

            var newExpression = Expression.New(_setterTupleConstructor, propertyExpression, valueExpression);
            _setters.Add(newExpression);
            return this;
        }
    }

    public sealed class UpdateSettersBuilder<TSource> : UpdateSettersBuilder
    {
        public UpdateSettersBuilder<TSource> SetProperty<TProperty>(
            Expression<Func<TSource, TProperty>> propertyExpression,
            Expression<Func<TSource, TProperty>> valueExpression)
        {
            SetProperty(propertyExpression, (LambdaExpression) valueExpression);
            return this;
        }

        public UpdateSettersBuilder<TSource> SetProperty<TProperty>(
            Expression<Func<TSource, TProperty>> propertyExpression,
            TProperty valueExpression)
        {
            SetProperty(propertyExpression, Expression.Constant(valueExpression, typeof(TProperty)));
            return this;
        }
    }

    #endregion
}