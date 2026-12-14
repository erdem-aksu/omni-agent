// ReSharper disable CheckNamespace

using System;
using OmniAgent.EventLogs;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.PeriodicBatching;

namespace Serilog;

public static class SerilogLoggerConfigurationEfCoreExtensions
{
    public static LoggerConfiguration EfCore(
        this LoggerSinkConfiguration loggerConfiguration,
        IServiceProvider serviceProvider,
        LogEventLevel restrictedToMinimumLevel = LogEventLevel.Verbose,
        Action<PeriodicBatchingSinkOptions>? configureBatchOptions = null,
        LoggingLevelSwitch? levelSwitch = null)
    {
        var options = new PeriodicBatchingSinkOptions
        {
            BatchSizeLimit = 50,
            Period = TimeSpan.FromSeconds(5),
            EagerlyEmitFirstEvent = true
        };

        configureBatchOptions?.Invoke(options);

        var sink = new SerilogEfCoreSink(serviceProvider);

        return loggerConfiguration.Sink(new PeriodicBatchingSink(sink, options), restrictedToMinimumLevel, levelSwitch);
    }
}