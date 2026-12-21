using System;
using System.Data.Common;
using System.Threading;
using EFCoreSecondLevelCacheInterceptor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace OmniAgent.EntityFrameworkCore.Cache;

/// <summary>
/// Skips caching a read whose parameter values are the current time. The cache key contains the parameter
/// values, so such a query gets a new key on every call and a cached result is never read again.
/// </summary>
public class CurrentTimeQueryIgnoreCachingProcessor : IDbCommandIgnoreCachingProcessor
{
    // A value this close to now changes within the lifetime of a cache entry, so the entry cannot be reused.
    private static readonly TimeSpan CurrentTimeWindow = TimeSpan.FromMinutes(15);

    private readonly DbCommandIgnoreCachingProcessor _inner;
    private readonly IEFSqlCommandsProcessor _sqlCommandsProcessor;

    public CurrentTimeQueryIgnoreCachingProcessor(
        IEFCachePolicyParser cachePolicyParser,
        IEFSqlCommandsProcessor sqlCommandsProcessor,
        IOptions<EFCoreSecondLevelCacheSettings> cacheSettings,
        IEFDebugLogger debugLogger,
        ILogger<DbCommandIgnoreCachingProcessor> logger)
    {
        _sqlCommandsProcessor = sqlCommandsProcessor;
        _inner = new DbCommandIgnoreCachingProcessor(
            cachePolicyParser,
            sqlCommandsProcessor,
            cacheSettings,
            debugLogger,
            logger
        );
    }

    public virtual (bool ShouldSkipProcessing, EFCachePolicy? CachePolicy) ShouldSkipProcessing(
        DbCommand? command,
        DbContext? context,
        CancellationToken cancellationToken)
    {
        var result = _inner.ShouldSkipProcessing(command, context, cancellationToken);

        // A write must keep its cache invalidation, so only reads are checked.
        return command != null
               && !result.ShouldSkipProcessing
               && !_sqlCommandsProcessor.IsCrudCommand(command.CommandText)
               && HasCurrentTimeParameter(command)
            ? (true, result.CachePolicy)
            : result;
    }

    public virtual bool ShouldSkipCachingResults(string commandText, object? value) =>
        _inner.ShouldSkipCachingResults(commandText, value);

    private static bool HasCurrentTimeParameter(DbCommand command)
    {
        foreach (DbParameter parameter in command.Parameters)
        {
            DateTime? value = parameter.Value switch
            {
                DateTime dateTime => dateTime,
                DateTimeOffset dateTimeOffset => dateTimeOffset.UtcDateTime,
                _ => null
            };

            if (value is { } time && IsCurrentTime(time))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCurrentTime(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            _ => value
        };

        return (utc - DateTime.UtcNow).Duration() <= CurrentTimeWindow;
    }
}